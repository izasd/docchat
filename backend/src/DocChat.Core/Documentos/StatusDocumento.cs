namespace DocChat.Core.Documentos;

/// <summary>As fases por que um documento passa depois do upload.</summary>
public enum StatusDocumento
{
    /// <summary>Recebido, esperando a vez de ser processado.</summary>
    Pendente,

    /// <summary>Texto sendo extraído, dividido em trechos e transformado em embeddings.</summary>
    Processando,

    /// <summary>Pronto para receber perguntas.</summary>
    Pronto,

    /// <summary>Não deu para processar; o motivo, para mostrar a quem enviou, fica no campo Erro.</summary>
    Erro,
}
