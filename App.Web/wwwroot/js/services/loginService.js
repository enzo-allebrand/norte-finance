// O token vem em RetornoApi.token e é gravado pelo requester.js (cookie NF-Token); aqui devolve só o usuário, ou
// { confirmacaoPendente: true } se o e-mail do cadastro ainda não foi confirmado.
async function Login_Logar(payload) {
    return extrairDadosRetorno(await Post('Login/Logar', payload));
}
