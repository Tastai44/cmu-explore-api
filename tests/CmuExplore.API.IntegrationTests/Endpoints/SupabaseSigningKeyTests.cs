using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using CmuExplore.API.Authentication;
using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>New Supabase projects sign access tokens with ES256 (an EC P-256 key in the JWKS), not RS256.</summary>
[Collection(PostgresCollection.Name)]
public class SupabaseSigningKeyTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task Es256Token_SignedWithAKeyFromTheJwks_IsAccepted()
    {
        using var client = PostgresApiFactory.WithToken(factory.CreateClient(),
            TestTokens.Supabase("seed-alice", "alice@example.com", key: TestTokens.EcJwksKey, algorithm: SecurityAlgorithms.EcdsaSha256));
        var me = await (await client.GetAsync("/api/users/seed-alice")).ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("seed-alice", me.GetProperty("uid").GetString());
    }

    [Fact]
    public async Task Es256Token_FromAnUnknownKey_IsRejected()
    {
        var stranger = new ECDsaSecurityKey(ECDsa.Create(ECCurve.NamedCurves.nistP256)) { KeyId = "test-jwks-ec-key" };
        using var client = PostgresApiFactory.WithToken(factory.CreateClient(),
            TestTokens.Supabase("seed-alice", "alice@example.com", key: stranger, algorithm: SecurityAlgorithms.EcdsaSha256));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/seed-alice")).StatusCode);
    }

    /// <summary>The retriever the API really uses, fed a JWKS document in the exact shape Supabase publishes.</summary>
    [Fact]
    public async Task Retriever_ReadsSupabasesEcJwks_AndItsKeysValidateAnEs256Token()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ec.ExportParameters(includePrivateParameters: false);
        var jwks = JsonSerializer.Serialize(new
        {
            keys = new[]
            {
                new
                {
                    alg = "ES256", crv = "P-256", ext = true, key_ops = new[] { "verify" }, kid = "supabase-kid",
                    kty = "EC", use = "sig", x = Base64UrlEncoder.Encode(p.Q.X!), y = Base64UrlEncoder.Encode(p.Q.Y!),
                },
            },
        });
        var configuration = await new SupabaseJwksRetriever(TestTokens.Issuer)
            .GetConfigurationAsync("https://example.supabase.co/auth/v1/.well-known/jwks.json", new FixedDocument(jwks), default);
        Assert.Single(configuration.SigningKeys);

        var token = TestTokens.Supabase("user-1", "u@example.com",
            key: new ECDsaSecurityKey(ec) { KeyId = "supabase-kid" }, algorithm: SecurityAlgorithms.EcdsaSha256);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = TestTokens.Issuer,
            ValidAudience = TestTokens.Audience,
            IssuerSigningKeys = configuration.SigningKeys,
        });
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    private sealed class FixedDocument(string json) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) => Task.FromResult(json);
    }
}
