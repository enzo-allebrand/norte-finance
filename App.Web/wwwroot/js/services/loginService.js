// O token vem em RetornoApi.token e é gravado pelo requester.js (cookie NF-Token); aqui devolve só o usuário.
async function Login_Logar(payload) {
    return extrairDadosRetorno(await Post('Login/Logar', payload));
}
