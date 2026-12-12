(() => {
  const get = id => document.getElementById(id);
  function showKey() {
    const key = location.hash.slice(1);
    history.replaceState(null, '', location.pathname);
    const valid = /^[A-F0-9]{64}$/.test(key);
    get('missing').classList.toggle('hidden', valid);
    get('guide').classList.toggle('hidden', !valid);
    get('endpoint').value = location.origin + '/widget';
    get('secret').value = valid ? key : '';
    get('copy-key').textContent = 'Скопировать ключ';
  }
  showKey();
  window.addEventListener('hashchange', showKey);
  function bind(button, field) {
    get(button).addEventListener('click', () => {
      const input = get(field);
      input.focus();
      input.select();
      input.setSelectionRange(0, input.value.length);
      let copied = false;
      try { copied = document.execCommand('copy'); } catch {}
      get(button).textContent = copied ? 'Скопировано' : 'Выделено · нажми «Скопировать»';
    });
  }
  bind('copy-url', 'endpoint');
  bind('copy-key', 'secret');
})();
