const KB = 1024;
const MB = 1024 * KB;

const megabytes = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 });

/**
 * O tamanho de um arquivo como a pessoa lê, em português: "2,1 MB", "512 KB", "800 B". Usa 1 MB = 1024 x 1024
 * bytes, a mesma conta do limite de 10 MB da API, para o número na tela nunca passar do limite sem ser recusado.
 */
export function formatFileSize(bytes: number): string {
  if (bytes >= MB) {
    return `${megabytes.format(bytes / MB)} MB`;
  }
  if (bytes >= KB) {
    return `${Math.round(bytes / KB)} KB`;
  }
  return `${bytes} B`;
}
