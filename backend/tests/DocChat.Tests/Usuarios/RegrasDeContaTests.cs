using DocChat.Core.Usuarios;

namespace DocChat.Tests.Usuarios;

public class RegrasDeContaTests
{
    [Theory]
    [InlineData("  Ana@Exemplo.COM ", "ana@exemplo.com")]
    [InlineData("bruno.silva+docs@empresa.com.br", "bruno.silva+docs@empresa.com.br")]
    public void NormalizarEmail_ApartaEColocaEmMinusculas(string email, string esperado)
    {
        Assert.Equal(esperado, RegrasDeConta.NormalizarEmail(email));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nao-e-email")]
    [InlineData("Ana <ana@exemplo.com>")]
    public void NormalizarEmail_RecusaEnderecosInvalidos(string? email)
    {
        Assert.Null(RegrasDeConta.NormalizarEmail(email));
    }

    [Fact]
    public void NormalizarEmail_RecusaEnderecoLongoDemais()
    {
        var email = new string('a', RegrasDeConta.TamanhoMaximoEmail) + "@exemplo.com";

        Assert.Null(RegrasDeConta.NormalizarEmail(email));
    }

    [Fact]
    public void NormalizarNome_TiraOsEspacosDasPontas()
    {
        Assert.Equal("Ana Souza", RegrasDeConta.NormalizarNome("  Ana Souza "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizarNome_RecusaNomeVazio(string? nome)
    {
        Assert.Null(RegrasDeConta.NormalizarNome(nome));
    }

    [Fact]
    public void NormalizarNome_AceitaOTamanhoMaximoERecusaUmCaractereAMais()
    {
        var maximo = new string('a', RegrasDeConta.TamanhoMaximoNome);

        Assert.Equal(maximo, RegrasDeConta.NormalizarNome(maximo));
        Assert.Null(RegrasDeConta.NormalizarNome(maximo + "a"));
    }

    [Theory]
    [InlineData(RegrasDeConta.TamanhoMinimoSenha, true)]
    [InlineData(RegrasDeConta.TamanhoMaximoSenha, true)]
    [InlineData(RegrasDeConta.TamanhoMinimoSenha - 1, false)]
    [InlineData(RegrasDeConta.TamanhoMaximoSenha + 1, false)]
    public void SenhaValida_ConfereOsLimitesDeTamanho(int tamanho, bool esperado)
    {
        Assert.Equal(esperado, RegrasDeConta.SenhaValida(new string('x', tamanho)));
    }

    [Fact]
    public void SenhaValida_RecusaSenhaNula()
    {
        Assert.False(RegrasDeConta.SenhaValida(null));
    }
}
