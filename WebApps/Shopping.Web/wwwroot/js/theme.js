/** Theme + optional RTL direction. Called from Blazor ThemeToggle / LangToggle. */
(function () {
  const root = () => document.documentElement;

  function persist(mode) {
    try {
      localStorage.setItem('theme', mode);
    } catch {
      /* ignore */
    }
  }

  function apply(mode) {
    const r = root();
    const dark = mode === 'dark';
    r.classList.toggle('dark', dark);
    r.dataset.theme = dark ? 'dark' : 'light';
    persist(mode);
  }

  window.themeInterop = {
    set(mode) {
      if (mode !== 'light' && mode !== 'dark') return;
      apply(mode);
    },
    toggle() {
      const r = root();
      const next = r.classList.contains('dark') ? 'light' : 'dark';
      apply(next);
    },
    get() {
      return root().classList.contains('dark') ? 'dark' : 'light';
    },
  };

  window.dirInterop = {
    set(dir) {
      if (dir !== 'ltr' && dir !== 'rtl') return;
      root().setAttribute('dir', dir);
      try {
        localStorage.setItem('dir', dir);
      } catch {
        /* ignore */
      }
    },
    get() {
      return root().getAttribute('dir') || 'ltr';
    },
  };

  /** Blazor IJSRuntime entry points — avoid dotted invoke paths */
  window.shoppingInterop = {
    toggleTheme() {
      window.themeInterop.toggle();
    },
    setTheme(mode) {
      window.themeInterop.set(mode);
    },
    setUiDirection(dir) {
      window.dirInterop.set(dir);
    },
  };
})();
