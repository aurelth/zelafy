// Roda antes do Angular: le a escolha de tema guardada e marca o <html>.
// A mesma regra vive no ThemeStore; o teste theme-init.spec.ts confere que as duas batem.
(function () {
  var mode = 'system';
  try {
    var stored = window.localStorage.getItem('zelafy-theme');
    if (stored === 'light' || stored === 'dark') mode = stored;
  } catch (e) {
    // Sem armazenamento (modo privado, bloqueio): segue a preferencia do sistema.
  }
  var dark =
    mode === 'dark' ||
    (mode === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);
  document.documentElement.setAttribute('data-theme', dark ? 'dark' : 'light');
})();
