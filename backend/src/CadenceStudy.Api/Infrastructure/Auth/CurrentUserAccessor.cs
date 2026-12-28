using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Infrastructure.Auth;

public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    public User? User =>
        httpContextAccessor.HttpContext?.Items.TryGetValue(AuthConstants.ValidatedUserItemKey, out var value) == true
            ? value as User
            : null;

    public User GetRequiredUser() =>
        User ?? throw new InvalidOperationException("Authenticated user is not available in the current request context.");
}
