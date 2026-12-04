using DocChat.Infra.Dados;

namespace DocChat.Api.Usuarios;

public record RegistrarRequest(string? Nome, string? Email, string? Senha);

public record UsuarioResponse(Guid Id, string Nome, string Email)
{
    public static UsuarioResponse De(User usuario) => new(usuario.Id, usuario.Nome, usuario.Email);
}

public record LoginRequest(string? Email, string? Senha);

public record LoginResponse(string Token, DateTimeOffset ExpiraEm, UsuarioResponse Usuario);
