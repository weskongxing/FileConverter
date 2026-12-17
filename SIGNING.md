# Code signing policy

Production signing is disabled pending an approved signing provider. No certificate or endorsement has been issued. The planned attribution after approval is “Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org)”.

Repository maintainer and proposed approver: [weskongxing](https://github.com/weskongxing). Reviewer assignments must be confirmed before signing. Only reviewed commits on integration may enter production. Signing requires manual approval in SignPath. We do not request signatures on third-party dependencies.

Privacy policy: File conversion runs locally. The runtime download and external links open only on user request. Restoring dependencies and obtaining signing attestations are build-time operations.

## Isolated Explorer menu tests

Local builds are unsigned. After the workflow is present on the default branch, dispatch it manually against integration. The menu-test workflow creates one non-exportable key on a disposable GitHub-hosted runner for both editions. Only a DER public certificate is embedded in the setup and MSI worker. The private key is deleted in a finally block. The workflow has read-only repository permissions and no release step. Keep test EXEs only for an explicitly authorized run. Anyone with artifact access can retrieve retained files.

Verify the installer SHA-256 and the certificate fingerprint against the run before approving machine-wide trust. Each run uses a new 30-day certificate. Test installers are not intended for long-term deployment. Uninstall the previous test build before changing signers. If another account still uses the package, trust is retained. The silent installer never grants new trust. The uninstaller may require elevation to remove trust.

## Release checklist

1. Obtain Foundation approval for this fork, its dependencies and the build chain. Confirm roles, metadata, publisher subject and privacy disclosures. Install the SignPath GitHub integration for this repository.
2. Register ZIP artifact configurations named components, msi and setup. Preserve Lite/ and Full/ subdirectories. Allow only files staged by Installer/Pack.ps1. Require Authenticode and trusted timestamps, including MSIX signing for Identity.msix. Validate both Worker variants and the managed binaries. Never sign the restored middleware separately.
3. After approval, set the publisher in Installer/Identity/AppxManifest.xml and review the display name. The app and MSI worker embed the manifest and read it through ShellIdentity.cs. Rebuild both. Verify old identity cleanup, registration and removal in an isolated Windows environment. Keep the development publisher blocked in production.
4. Restrict the production environment to integration. Store SIGNPATH_API_TOKEN as an environment secret. Set SIGNPATH_SUBJECT, SIGNPATH_ORGANIZATION_ID, SIGNPATH_PROJECT_SLUG, SIGNPATH_POLICY_SLUG, SIGNPATH_APPROVED_SHA and RELEASE_DRAFT_ID as environment variables. Keep real values out of the repository. Use the numeric ID of the existing empty draft titled File Converter followed by the display version. Set its target to the full approved integration SHA. A temporary GitHub draft tag or the expected version tag is accepted. The Git tag must not exist yet.
5. For checks only, leave both manual inputs empty or disabled. To sign, enable sign_draft only. Approve the three SignPath requests individually. StageFiles.ps1 and VerifyStage.ps1 enforce the file inventory, publisher and timestamps. InstallerDesktop.ps1 compares the embedded MSI and payload to the staged files. This run uploads two installers and SHA256SUMS.txt to the draft and stops. Inspect partial uploads manually before retrying.
6. Download the draft assets privately. Check hashes, signatures and provenance. Test clean install, in-use upgrade, cancel, repair, uninstall, Explorer and desktop responsiveness on isolated Windows 10/11 x64 machines. Include Lite without .NET and Full offline. Record results privately. Any code change requires a fresh review.
7. Only after acceptance, dispatch again with sign_draft disabled and accepted_sha256 set to the SHA-256 of the tested SHA256SUMS.txt file. The publish job downloads the same assets and checks digests, signatures, timestamps, attestations, branch and draft before publishing by numeric ID with the final version tag. Verify the public release and tag afterwards. No release artifacts are rebuilt by this job.

## Interrupted uploads

Preserve the original attested installers and checksum file in a controlled location before recovery. Use the same approved commit, environment and draft. Only when the original three files are available in dist and the original checksum file digest has been independently confirmed, set RECOVERY_SHA256 to that digest and run Installer/ReleaseDraft.ps1 in Resume mode. The script verifies the manifest, signatures, provenance and existing remote digests before filling missing entries. It does not replace an attachment or publish. Stop on mismatch or unavailable originals. Resume is separate from the ordinary signing workflow.

VerifyStage compares PE contents excluding signing fields and certificate padding, MSIX entries excluding the signature and content-type metadata, and WiX-decompiled installer definitions and payloads. Recheck these comparisons with actual returned artifacts during the first approved run. Both editions include FileConverter.App.exe and the root Uninstall.exe. Include both in the components configuration.
