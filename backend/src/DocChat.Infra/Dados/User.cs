namespace DocChat.Infra.Dados;

public class User
{
    /// <summary>Gerado pelo Npgsql quando o usuário é adicionado ao DbContext (UUID versão 7).</summary>
    public Guid Id { get; set; }

    public required string Nome { get; set; }

    /// <summary>Sempre em minúsculas, para o e-mail ser único sem diferenciar maiúsculas.</summary>
    public required string Email { get; set; }

    /// <summary>Hash PBKDF2 gerado pelo PasswordHasher do ASP.NET Core (inclui salt e versão do algoritmo).</summary>
    public required string SenhaHash { get; set; }

    public DateTime CriadoEm { get; set; }
}
