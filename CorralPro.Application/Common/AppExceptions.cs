namespace CorralPro.Application.Common;

public abstract class AppException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class BadRequestAppException(string message) : AppException(message, 400);
public sealed class UnauthorizedAppException(string message) : AppException(message, 401);
public sealed class PaymentRequiredAppException(
    string message,
    string code = "SUBSCRIPTION_REQUIRED",
    string? whatsappUrl = null) : AppException(message, 402)
{
    public string Code { get; } = code;
    public string? WhatsappUrl { get; } = whatsappUrl;
}
public sealed class ForbiddenAppException(string message) : AppException(message, 403);
public sealed class NotFoundAppException(string message) : AppException(message, 404);
public sealed class ConflictAppException(string message) : AppException(message, 409);
