/**
 * As teclas de uma lista de abas: as setas, Home e End vão à aba vizinha, à primeira e à última. Devolve a aba que passa a
 * valer e já leva o foco para ela; nulo se a tecla não é de abas. Vai no `keydown` de cada aba (`role="tab"`), que devem
 * ser irmãs, na mesma ordem de `order`.
 */
export function moveAmongTabs<T>(event: KeyboardEvent, order: readonly T[], current: T): T | null {
  const index = order.indexOf(current);
  const last = order.length - 1;
  const targets: Readonly<Record<string, number>> = {
    ArrowRight: index === last ? 0 : index + 1,
    ArrowLeft: index === 0 ? last : index - 1,
    Home: 0,
    End: last,
  };
  if (!(event.key in targets)) {
    return null;
  }
  event.preventDefault();
  const next = targets[event.key];
  const tabs = (event.currentTarget as HTMLElement).parentElement?.querySelectorAll<HTMLElement>(
    '[role="tab"]',
  );
  tabs?.item(next).focus();
  return order[next];
}
