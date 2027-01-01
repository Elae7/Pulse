(() => {
  const dialog = document.querySelector('dialog');
  if (!dialog) return;
  const preview = dialog.querySelector('img');
  function open(image) {
    if (!image || !image.getAttribute('src')) return;
    preview.src = image.src;
    preview.alt = image.alt;
    preview.hidden = false;
    dialog.showModal();
  }
  const main = document.querySelector('#zoom');
  if (main) main.onclick = () => open(document.querySelector('#shot'));
  document.querySelectorAll('[data-zoom]').forEach(button => {
    button.addEventListener('click', () => open(document.getElementById(button.dataset.zoom)));
  });
  const widget = document.querySelector('#miniShot');
  if (widget) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'widget-zoom';
    button.setAttribute('aria-label', 'Увеличить виджет');
    widget.before(button);
    button.append(widget);
    button.onclick = () => open(widget);
  }
  dialog.onclick = event => {
    if (event.target === dialog || event.target.closest('button')) dialog.close();
  };
  dialog.addEventListener('close', () => {
    preview.hidden = true;
    preview.removeAttribute('src');
  });
})();
