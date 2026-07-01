/** Opens the default mail client with a pre-built mailto URL without unloading the Blazor page. */
window.contactInterop = {
  navigateMailto: function (url) {
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.rel = 'noopener noreferrer';
    document.body.appendChild(anchor);
    anchor.click();
    document.body.removeChild(anchor);
  },
};
