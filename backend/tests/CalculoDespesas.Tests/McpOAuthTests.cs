using CalculoDespesas.Domain.Mcp;

namespace CalculoDespesas.Tests;

public class McpOAuthTests
{
    [Fact]
    public void Pkce_s256_valida_corretamente_e_rejeita_verifiers_invalidos()
    {
        var verifier = PkceOAuthHelper.GerarTokenSeguro(36); // 48 chars
        var challenge = PkceOAuthHelper.CalcularCodeChallengeS256(verifier);

        Assert.True(PkceOAuthHelper.ValidarPkceS256(verifier, challenge));
        Assert.False(PkceOAuthHelper.ValidarPkceS256(verifier + "x", challenge));
        Assert.False(PkceOAuthHelper.ValidarPkceS256("curto", challenge));
        Assert.False(PkceOAuthHelper.ValidarPkceS256(null, challenge));
    }

    [Fact]
    public void Redirect_uri_aceita_https_e_localhost_e_rejeita_esquemas_inseguros()
    {
        Assert.True(PkceOAuthHelper.RedirectUriPermitida("https://claude.ai/api/mcp/auth_callback"));
        Assert.True(PkceOAuthHelper.RedirectUriPermitida("https://chatgpt.com/connector_platform_oauth_redirect"));
        Assert.True(PkceOAuthHelper.RedirectUriPermitida("http://localhost:3000/callback"));
        Assert.True(PkceOAuthHelper.RedirectUriPermitida("http://127.0.0.1:8080/cb"));

        Assert.False(PkceOAuthHelper.RedirectUriPermitida("http://evil.example.com/cb"));
        Assert.False(PkceOAuthHelper.RedirectUriPermitida("javascript:alert(1)"));
        Assert.False(PkceOAuthHelper.RedirectUriPermitida("https://claude.ai/cb#fragment"));
    }
}
