# Explorer identity signing

Only Identity.msix is signed. The Full and Lite installers ship the same signed identity and the same DER public certificate. Neither installer nor the application binaries acquire a verified publisher. Verify installer SHA-256 and GitHub attestations before approving trust.

## Signing boundary

Local builds and Windows checks are unsigned. Dispatch Signed Explorer identity on integration only. The production environment limits deployments to integration. FC_MENU_IDENTITY holds the base64 PKCS#12 in encrypted environment storage. Only the hosted signing step receives it. No PFX or certificate file belongs in Git. MenuSigner.sha256 pins the DER certificate digest. The signing job timestamps the MSIX and removes the temporary key before dependency restore. Protect integration and workflow edits since anyone who can run modified steps in production could read the secret.

## Operations

- verify builds and validates both editions without retaining installers.
- test retains two EXEs and SHA256SUMS.txt as a one-day Actions artifact. This artifact may be accessible to repository readers.
- draft requires FC_APPROVED_SHA equal to the reviewed integration tip and RELEASE_DRAFT_ID selecting the empty draft at that commit. It attests both EXEs and uploads only the two installers and checksum file.
- publish requires separate authorization and the SHA-256 of the exact tested SHA256SUMS.txt. It verifies the draft, branch, hashes and workflow attestations without rebuilding.

## Rotation

Rotate before the 90-day build cutoff. Generate the new code-signing identity on an isolated runner, preserving the exact publisher. Seal the base64 PFX to the GitHub environment encryption key before transfer. Review the new DER SHA-256 and update the pin and secret together. Increase the internal MSIX version on signer changes. Test both editions before approving a draft.

On Windows 11 the installer asks before adding machine-wide Trusted People trust. Decline on a new installation selects classic menus. A missing replacement trust on upgrade requires an interactive decision. Retain the previous trust until the replacement has registered. Other accounts using the package prevent retirement. Never remove preexisting user-managed certificates. A denied cleanup prompt may require a repair and subsequent removal.

## Privacy

Conversion runs locally. Runtime downloads and external links open only on request.
