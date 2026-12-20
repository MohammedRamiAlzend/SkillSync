# Email

External e-mail alert providers behind `IExternalEmailNotifier`:
`UnconfiguredEmailNotifier` (explicit not-sent, the default until a real
provider is wired at deployment) and `DevSimulationEmailNotifier`
(Development only, records messages locally; refused outside Development).
No real keys in the repository.
