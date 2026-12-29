// Aviso de cookies (biblioteca CookieConsent v3, a mesma do Portal do Servidor). O app só usa itens necessários:
// não há o que recusar, o aviso informa. Cookie novo no front: incluir na tabela e na política de privacidade.
$(function () {
    CookieConsent.run({
        disablePageInteraction: false,
        guiOptions: {
            consentModal: { layout: 'box', position: 'bottom right', equalWeightButtons: true, flipButtons: false },
            preferencesModal: { layout: 'box', position: 'right', equalWeightButtons: true, flipButtons: false }
        },
        categories: {
            necessary: { readOnly: true, enabled: true }
        },
        language: {
            default: 'pt',
            translations: {
                pt: {
                    consentModal: {
                        title: 'Gerenciamento de Cookies',
                        description: 'O Norte usa somente cookies essenciais, para manter você conectado com segurança. Saiba como seus dados são tratados na <a href="/politica-privacidade">Política de Privacidade</a>.',
                        acceptAllBtn: 'Entendi e Aceito',
                        showPreferencesBtn: 'Detalhar Cookies'
                    },
                    preferencesModal: {
                        title: 'Cookies Utilizados',
                        savePreferencesBtn: 'Salvar e Voltar',
                        closeIconLabel: 'Fechar',
                        sections: [{
                            title: 'Estritamente Necessários',
                            description: 'Indispensáveis para o Norte funcionar. Não usamos cookies de publicidade nem de análise.',
                            linkedCategory: 'necessary',
                            cookieTable: {
                                headers: { name: 'Nome', domain: 'Duração', desc: 'Finalidade' },
                                body: [
                                    { name: 'NF-Token', domain: 'Sessão ou "Mantenha-me conectado"', desc: 'Mantém você conectado.' },
                                    { name: 'cc_cookie', domain: '6 meses', desc: 'Lembra que você já viu este aviso.' },
                                    { name: 'norte_theme', domain: 'Até limpar o navegador', desc: 'Tema claro ou escuro (fica só neste aparelho).' },
                                    { name: 'norte_banco_extrato', domain: 'Até limpar o navegador', desc: 'Último banco escolhido na importação (fica só neste aparelho).' },
                                    { name: 'norte_hide_values', domain: 'Até limpar o navegador', desc: 'Ocultar valores no início (fica só neste aparelho).' },
                                    { name: 'norte_push_*', domain: 'Até limpar o navegador', desc: 'Lembretes ativados neste aparelho.' },
                                    { name: 'norte_destino, norte_pular_inicio', domain: 'Até fechar o navegador', desc: 'Voltar à tela certa depois de entrar e não repetir as boas-vindas.' }
                                ]
                            }
                        }]
                    }
                }
            }
        }
    });
});
