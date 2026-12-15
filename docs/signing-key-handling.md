# Signing key handling

- No key exists yet. Every build so far is debug-signed and must not be handed to anyone.
- The release key and its passwords never enter the repository, the project settings, the build log or the archive. The release gate fails a package that contains key material or a `storepass`/`keypass` value.
- Keep the key in two places owned by the owner (a password manager file store and an offline copy). Losing it means a new app listing, unless the store holds the upload key (use the store's app signing).
- On a runner the key and passwords come from the runner's secret store as environment variables, read only by the build step.
- Open: the owner creates the key and records who holds the copies.
