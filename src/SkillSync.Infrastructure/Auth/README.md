# Auth

Google/GitHub OAuth providers behind `IExternalAuthProvider`
(`OAuthProviders.cs`): authorization URL + code exchange over HTTPS,
verified-e-mail extraction (Google `email_verified`, GitHub primary
verified address). Client id/secret come from configuration/environment
only; absent keys = explicitly Unconfigured and the sign-in button is
hidden. `OAuth:DevSimulation=true` simulates both providers locally and
is refused outside Development at startup. No secrets in the repository.
