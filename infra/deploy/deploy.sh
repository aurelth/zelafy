#!/usr/bin/env bash
# Deploy do ambiente Development. Roda NA VPS, chamado pelo workflow cd-development.yml por ssh:
#
#   printf '%s\n' "$TOKEN" | bash deploy.sh <tag> <usuario-do-ghcr>
#
# O token (leitura de pacotes do GHCR) entra pela entrada padrao, nunca pela linha de comando, porque a linha de
# comando aparece na lista de processos. Este script mora em ~/zelafy/development/, ao lado do compose.yaml e do
# .env (gravado pelo workflow, nunca versionado).
#
# Fluxo: baixa as imagens (se falhar, nada mudou), sobe o compose, espera a API ficar pronta com a versao certa e,
# se nao ficar, volta sozinho para a versao anterior. So depois de um deploy bom guarda a tag e apaga imagens velhas.
# Limite conhecido: as migrations do banco so andam para a frente; o rollback volta o codigo, nao o banco.
set -Eeuo pipefail

DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DIR
readonly STATE_DIR="$DIR/state"

# Valores de teste podem ser trocados por variavel de ambiente; os padroes sao os de verdade.
readonly IMAGE_PREFIX="${ZELAFY_IMAGE_PREFIX:-ghcr.io/aurelth/zelafy}"
readonly READY_TIMEOUT="${ZELAFY_READY_TIMEOUT:-150}"
readonly POLL_INTERVAL="${ZELAFY_POLL_INTERVAL:-3}"
readonly REGISTRY="${IMAGE_PREFIX%%/*}"
readonly TAG_PATTERN='^sha-[0-9a-f]{7,40}$'

log() { printf '[deploy %s] %s\n' "$(date -u +%H:%M:%S)" "$*"; }
die() { printf '[deploy] ERRO: %s\n' "$*" >&2; exit 1; }

# ---- entrada -----------------------------------------------------------------------------------------------
[[ $# -eq 2 ]] || die "uso: printf '%s\\n' \"\$TOKEN\" | bash deploy.sh <tag> <usuario-do-ghcr>"
readonly TAG="$1"
readonly GHCR_USER="$2"
[[ $TAG =~ $TAG_PATTERN ]] || die "tag invalida (esperado sha-<commit>): $TAG"
[[ $GHCR_USER =~ ^[A-Za-z0-9][A-Za-z0-9-]{0,38}$ ]] || die "usuario do GHCR invalido"
IFS= read -r TOKEN || true
[[ -n ${TOKEN:-} ]] || die "o token do GHCR nao chegou pela entrada padrao"
[[ -f $DIR/compose.yaml ]] || die "falta $DIR/compose.yaml"
[[ -f $DIR/.env ]] || die "falta $DIR/.env (o workflow o grava antes de chamar este script)"

# ---- um deploy de cada vez -----------------------------------------------------------------------------------
mkdir -p "$STATE_DIR"
exec 9>"$STATE_DIR/deploy.lock"
flock -n 9 || die "ja existe um deploy em andamento"

# ---- configuracao do Docker isolada --------------------------------------------------------------------------
# A VPS e compartilhada: o login no GHCR deste script nao pode sobrescrever (nem apagar, no logout) as credenciais
# que outras aplicacoes guardam no ~/.docker do mesmo usuario.
export DOCKER_CONFIG="$DIR/.docker"
mkdir -p "$DOCKER_CONFIG"
chmod 700 "$DOCKER_CONFIG"
if [[ -d $HOME/.docker/cli-plugins && ! -e $DOCKER_CONFIG/cli-plugins ]]; then
  ln -s "$HOME/.docker/cli-plugins" "$DOCKER_CONFIG/cli-plugins"
fi
docker compose version >/dev/null 2>&1 || die "o plugin docker compose nao foi encontrado com a configuracao isolada"

compose_tag="$TAG"
compose() {
  ZELAFY_TAG="$compose_tag" ZELAFY_IMAGE_PREFIX="$IMAGE_PREFIX" \
    docker compose --project-directory "$DIR" --env-file "$DIR/.env" --file "$DIR/compose.yaml" "$@"
}

logged_in=0
# shellcheck disable=SC2329  # chamada pelo trap abaixo
cleanup() {
  if [[ $logged_in -eq 1 ]]; then docker logout "$REGISTRY" >/dev/null 2>&1 || true; fi
}
trap cleanup EXIT

# ---- funcoes -------------------------------------------------------------------------------------------------
read_state() { # le state/<nome>; ignora conteudo que nao seja uma tag valida
  local value=""
  if [[ -f $STATE_DIR/$1 ]]; then value="$(tr -d '\r\n ' <"$STATE_DIR/$1")"; fi
  if [[ -n $value && ! $value =~ $TAG_PATTERN ]]; then
    log "aviso: state/$1 tem conteudo invalido e foi ignorado"
    value=""
  fi
  printf '%s' "$value"
}

write_state() { # grava de forma atomica
  printf '%s\n' "$2" >"$STATE_DIR/$1.new"
  mv -f "$STATE_DIR/$1.new" "$STATE_DIR/$1"
}

http_get() {
  if command -v curl >/dev/null 2>&1; then
    curl -fsS --max-time 5 "$1"
  else
    wget -q -T 5 -O - "$1"
  fi
}

api_ready() { # a API (alcancada de dentro da rede do compose, pelo container web) diz que o banco responde
  local out
  out="$(compose exec -T web wget -q -T 3 -O - http://api:8080/healthz/ready 2>/dev/null)" || return 1
  [[ $out == "ready" ]]
}

host_serves() { # o que o nginx da VPS enxerga (porta publicada, container web e proxy ate a API) e, pela versao, que e a tag nova e nao um container antigo
  local addr health version
  addr="$(compose port web 8080 2>/dev/null)" || return 1
  [[ -n $addr ]] || return 1
  health="$(http_get "http://$addr/healthz" 2>/dev/null)" || return 1
  [[ $health == "ok" ]] || return 1
  version="$(http_get "http://$addr/api/version" 2>/dev/null)" || return 1
  [[ $version == *"\"$1\""* ]]
}

healthy() { api_ready && host_serves "$1"; }

wait_until_healthy() {
  local deadline=$((SECONDS + READY_TIMEOUT))
  until healthy "$1"; do
    if ((SECONDS >= deadline)); then return 1; fi
    sleep "$POLL_INTERVAL"
  done
}

diagnose() {
  echo "---- containers"
  compose ps -a 2>&1 || true
  # So Error e Fatal: os avisos podem trazer o codigo de login (remetente de desenvolvimento) e este texto vai para o log do CI.
  echo "---- ultimos erros da API (avisos ficam de fora de proposito)"
  { compose logs --no-log-prefix --tail 200 api 2>&1 || true; } \
    | { grep -E '^[^{]|"@l":"(Error|Fatal)"' || true; } \
    | { grep -v 'Código de login' || true; } \
    | sed -E 's/(Password|Pwd)=[^;"]*/\1=***/Ig' \
    | tail -40
}

prune_old_images() { # so as imagens deste projeto; nunca "docker image prune", porque a VPS e compartilhada
  local ref tag
  while IFS= read -r ref; do
    case $ref in
      "$IMAGE_PREFIX"/api:* | "$IMAGE_PREFIX"/web:*)
        tag="${ref##*:}"
        if [[ $tag == "<none>" || $tag == "$1" || $tag == "$2" ]]; then continue; fi
        docker image rm "$ref" >/dev/null 2>&1 || log "aviso: nao consegui remover $ref"
        ;;
    esac
  done < <(docker image ls --format '{{.Repository}}:{{.Tag}}' 2>/dev/null || true)
}

# ---- deploy --------------------------------------------------------------------------------------------------
running="$(read_state current)"
log "versao em execucao: ${running:-nenhuma (primeiro deploy)}; versao nova: $TAG"

log "login no $REGISTRY (configuracao do Docker isolada em $DOCKER_CONFIG)"
printf '%s\n' "$TOKEN" | docker login "$REGISTRY" -u "$GHCR_USER" --password-stdin >/dev/null \
  || die "o login no $REGISTRY falhou"
logged_in=1
unset TOKEN

log "baixando as imagens $TAG"
compose pull --quiet api web || die "nao consegui baixar as imagens; nada foi alterado no servidor"

log "subindo o compose"
if compose up -d --remove-orphans && wait_until_healthy "$TAG"; then
  write_state current "$TAG"
  if [[ -n $running && $running != "$TAG" ]]; then write_state previous "$running"; fi
  prune_old_images "$(read_state current)" "$(read_state previous)"
  log "deploy concluido: $TAG"
  exit 0
fi

log "o deploy de $TAG nao ficou saudavel em ${READY_TIMEOUT}s"
diagnose

if [[ -z $running ]]; then
  log "primeiro deploy: nao ha versao anterior para voltar; os containers ficam como estao para investigacao"
  exit 2
fi

log "voltando para a versao anterior ($running)"
compose_tag="$running"
if compose up -d --remove-orphans && wait_until_healthy "$running"; then
  log "rollback concluido: $running voltou a responder (o banco nao volta: migrations so andam para a frente)"
  exit 1
fi
diagnose
log "ERRO: o rollback tambem falhou; o ambiente precisa de olhar manual"
exit 2
