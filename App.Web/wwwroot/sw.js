// Service worker só das notificações. Sem cache de páginas de propósito: o app depende da API e uma versão
// antiga guardada no aparelho atrapalharia mais do que ajudaria. Fica na raiz para valer no site inteiro.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', evento => evento.waitUntil(self.clients.claim()));

self.addEventListener('push', evento => {
    let dados = {};
    try {
        dados = evento.data ? evento.data.json() : {};
    } catch (e) {
        // Conteúdo ilegível: mostra o texto padrão (o navegador exige uma notificação para cada push).
    }

    evento.waitUntil(self.registration.showNotification(dados.titulo || 'Norte', {
        body: dados.corpo || 'Registre os gastos do dia.',
        icon: '/images/icon-192.png',
        badge: '/images/badge-96.png',
        tag: 'lembrete',
        renotify: true,
        lang: 'pt-BR',
        data: { url: dados.url || '/agenda', urlSemGastos: dados.urlSemGastos },
        // Botões só aparecem no Android e no computador; no iPhone vale o toque.
        actions: dados.urlSemGastos
            ? [{ action: 'gasto', title: 'Registrar gasto' }, { action: 'sem-gastos', title: 'Não tive gastos' }]
            : []
    }));
});

self.addEventListener('notificationclick', evento => {
    evento.notification.close();
    const dados = evento.notification.data || {};
    evento.waitUntil(abrir((evento.action === 'sem-gastos' && dados.urlSemGastos) || dados.url || '/agenda'));
});

// Reaproveita uma janela já aberta do app; senão abre outra.
async function abrir(caminho) {
    const destino = new URL(caminho, self.location.origin);
    if (destino.origin !== self.location.origin) {
        return;
    }

    const janelas = await self.clients.matchAll({ type: 'window' });
    for (const janela of janelas) {
        try {
            await janela.navigate(destino.href);
            await janela.focus();
            return;
        } catch (e) {
            // Janela que não aceita navegação: tenta a próxima.
        }
    }
    await self.clients.openWindow(destino.href);
}
