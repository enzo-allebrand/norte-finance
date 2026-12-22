// Aplica o tema salvo antes de a página pintar (carregado de forma síncrona no <head>, sem piscar).
// Mesma chave do app Angular ("norte_theme"): quem já usava mantém a preferência.
// Fica em arquivo próprio (não inline) por causa da Content-Security-Policy (script-src 'self').
(function () {
    try {
        var tema = localStorage.getItem('norte_theme');
        document.documentElement.setAttribute('data-theme', tema === 'dark' ? 'dark' : 'light');
    } catch (e) {
        document.documentElement.setAttribute('data-theme', 'light');
    }
})();
