// Telas logadas: sem o cookie da sessão (NF-Token), vai para o login antes de a página pintar.
// Só confere se o cookie existe; quem valida o token é a API (401 -> requester.js volta para o login).
(function () {
    var temToken = document.cookie.split(';').some(function (parte) {
        var item = parte.trim();
        return item.indexOf('NF-Token=') === 0 && item.length > 'NF-Token='.length;
    });

    if (!temToken) {
        window.location.replace('/login');
    }
})();
