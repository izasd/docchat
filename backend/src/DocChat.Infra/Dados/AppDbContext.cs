using DocChat.Core.Conversas;
using DocChat.Core.Documentos;
using DocChat.Core.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Infra.Dados;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentFile> DocumentFiles => Set<DocumentFile>();
    public DbSet<DocumentPage> DocumentPages => Set<DocumentPage>();
    public DbSet<Chunk> Chunks => Set<Chunk>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Ativa a extensão pgvector (CREATE EXTENSION IF NOT EXISTS vector). Ela traz o tipo
        // vector(N), onde ficam os embeddings, e os operadores de distância da busca por similaridade.
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<User>(usuario =>
        {
            usuario.Property(u => u.Nome).HasMaxLength(RegrasDeConta.TamanhoMaximoNome);
            usuario.Property(u => u.Email).HasMaxLength(RegrasDeConta.TamanhoMaximoEmail);
            usuario.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Document>(documento =>
        {
            documento.Property(d => d.NomeArquivo).HasMaxLength(RegrasDeDocumento.TamanhoMaximoNomeArquivo);
            documento.Property(d => d.Erro).HasMaxLength(500);

            // Texto ("Pronto") em vez de número: o banco fica legível e a ordem do enum pode mudar.
            documento.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);

            // Os documentos são sempre lidos por usuário, do mais recente para o mais antigo.
            documento.HasIndex(d => new { d.UserId, d.CriadoEm });

            // Apagar uma conta apaga os documentos dela.
            documento.HasOne<User>()
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DocumentFile>(arquivo =>
        {
            arquivo.HasKey(a => a.DocumentId);

            // Apagar um documento apaga o PDF dele, se ainda não tiver sido processado.
            arquivo.HasOne<Document>()
                .WithOne(d => d.Arquivo)
                .HasForeignKey<DocumentFile>(a => a.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DocumentPage>(pagina =>
        {
            pagina.HasKey(p => new { p.DocumentId, p.Numero });

            // Apagar um documento apaga as páginas dele.
            pagina.HasOne<Document>()
                .WithMany(d => d.Paginas)
                .HasForeignKey(p => p.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Chunk>(trecho =>
        {
            trecho.HasKey(t => new { t.DocumentId, t.Ordem });

            trecho.Property(t => t.Embedding).HasColumnType($"vector({Chunk.DimensoesDoEmbedding})");

            // Índice HNSW: acha os vetores mais próximos sem comparar a pergunta com todos os trechos.
            // vector_cosine_ops porque a busca ordena pela distância de cosseno (operador <=>).
            trecho.HasIndex(t => t.Embedding)
                .HasMethod("hnsw")
                .HasOperators("vector_cosine_ops");

            // Apagar um documento apaga os trechos dele.
            trecho.HasOne(t => t.Documento)
                .WithMany(d => d.Trechos)
                .HasForeignKey(t => t.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Conversation>(conversa =>
        {
            conversa.Property(c => c.Titulo).HasMaxLength(RegrasDeConversa.TamanhoMaximoDoTitulo);

            // As conversas são sempre lidas por usuário, da mais recente para a mais antiga.
            conversa.HasIndex(c => new { c.UserId, c.CriadoEm });

            // Apagar uma conta apaga as conversas dela.
            conversa.HasOne<User>()
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Message>(mensagem =>
        {
            mensagem.Property(m => m.Papel).HasConversion<string>().HasMaxLength(20);

            // As fontes só são lidas junto com a mensagem, então ficam numa coluna jsonb dela.
            mensagem.OwnsMany(m => m.Fontes, fonte => fonte.ToJson());

            // O histórico é lido em ordem, por conversa.
            mensagem.HasIndex(m => new { m.ConversationId, m.CriadoEm });

            // Apagar uma conversa apaga as mensagens dela.
            mensagem.HasOne<Conversation>()
                .WithMany(c => c.Mensagens)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
