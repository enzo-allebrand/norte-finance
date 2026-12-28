// Telas logadas: sem o cookie da sessão (NF-Token), vai para o login antes de a página pintar.
// Só confere se o cookie existe; quem valida o token é a API (401 -> requester.js volta para o login).
(function () {
    var temToken = document.cookie.split(';').some(function (parte) {
        var item = parte.trim();
        return item.indexOf('NF-Token=') === 0 && item.length > 'NF-Token='.length;
    });

    if (!temToken) {
        // Aberto pela notificação com a sessão encerrada: o login volta para o dia certo da agenda.
        if (window.location.pathname.toLowerCase() === '/agenda') {
            try {
                sessionStorage.setItem('norte_destino', '/agenda' + window.location.search);
            } catch (e) { /* armazenamento bloqueado: volta para o início */ }
        }
        window.location.replace('/login');
    }
})();
