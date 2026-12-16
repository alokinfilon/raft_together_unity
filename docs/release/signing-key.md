# Upload key procedure (draft)

No key exists. This page does not hold or describe any secret. See also `docs/signing-key-handling.md`.

1. Read the current store documentation on the upload key against the app signing key, validity requirements, reset options and the store's signing service; log it in `verification-log.md`.
2. Owner and Dev A generate the upload key on a trusted machine. The key file and passwords stay outside the repository and the project settings and reach the runner only as environment secrets (`RAFT_KEYSTORE`, `RAFT_KEYSTORE_PASS`, `RAFT_KEY_ALIAS`, `RAFT_KEY_PASS`).
3. Offline encrypted backup in two places both developers can reach; the password kept separately. Dev B restores it on another machine and checks the fingerprint; record the date, not the secret.
4. **Lost or leaked key:** stop uploads; ask the store for an upload-key reset (needs the owner's account); rotate the runner secrets; record the date and the cause here.
5. How the signing is handed to Unity in a batch build (settings vs command line) is **not verified**: do it on the pinned version without writing any password into `ProjectSettings`, then record the method.

Status: steps 1 to 5 not started.
