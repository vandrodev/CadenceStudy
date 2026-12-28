# Security Policy

## Reporting a Vulnerability

Please **do not** report security vulnerabilities through public GitHub issues, pull requests, or discussions.

Instead, report them privately using **GitHub Private Vulnerability Reporting**:

1. Open the **Security** tab of this repository.
2. Click **Report a vulnerability**.
3. Provide a clear description, reproduction steps, affected component/route, and potential impact.

I will acknowledge receipt and evaluate the report as soon as possible. Please allow reasonable time for investigation and remediation before any public disclosure.

## Security Expectations in This Repository

- **No committed secrets:** AI API keys, OAuth/OIDC client secrets, certificates, and tokens must never be committed to version control.
  - Development uses local `.NET Secret Manager` (`dotnet user-secrets`).
  - Production uses a Secret Manager or environment variables.
- **Server-only AI configuration:** Client-supplied AI API keys, `BaseUrl`, or `Model` overrides are rejected by the backend (`400 Bad Request`).
- **Authentication & isolation:** The target MVP enforces Google OpenID Connect (verified email + `iss`/`sub` identity), invite-only access, `HttpOnly`/`Secure`/`SameSite=Lax` cookies, CSRF protection, strict owner isolation, and immediate server-side blocking.
- **No sensitive logging:** Secrets, API keys, OIDC tokens, cookies, and CSRF tokens must never be logged.
- **Dependencies:** Automated vulnerability checks run in CI (`dotnet list package --vulnerable` and `npm audit --omit=dev`).
