namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class AiProviderNotConfiguredException(string message) : InvalidOperationException(message);
