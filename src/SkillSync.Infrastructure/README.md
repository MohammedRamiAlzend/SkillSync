# src/SkillSync.Infrastructure

Infrastructure layer: EF Core persistence, security (PBKDF2 + JWT), demo seeding, ATS CV document generation (`Documents/`). Implements Application ports.

## Files

- `DependencyInjection.cs`
- `SkillSync.Infrastructure.csproj`

External e-mail alerts live in `Email/` (Unconfigured default, DevSimulation in Development only). Google/GitHub OAuth providers live in `Auth/` (keys from config/env, Unconfigured hides the button, DevSimulation in Development only).
