# Code signing policy

SignPath Foundation approval is pending application. No certificate or endorsement has been issued. The planned attribution after approval is “Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org)”.

Repository maintainer and proposed approver: [weskongxing](https://github.com/weskongxing). Reviewer assignments must be confirmed before signing. Only reviewed commits on integration may enter production. Signing requires manual approval in SignPath. We do not request signatures on third-party dependencies.

Privacy policy: File conversion runs locally. The runtime download and external links open only on user request. Restoring dependencies and obtaining signing attestations are build-time operations.

## Release checklist

1. Obtain Foundation approval for this fork, its dependencies and the build chain. Confirm roles, metadata, publisher subject and privacy disclosures. Install the SignPath GitHub integration for this repository.
2. Register ZIP artifact configurations named components, msi and setup. Preserve Lite/ and Full/ subdirectories. Allow only files staged by Installer/Pack.ps1. Require Authenticode and trusted timestamps, including MSIX signing for Identity.msix. Validate both Worker variants and the managed binaries. Never sign the restored middleware separately.
3. In a reviewed change replace the developer publisher in Installer/Identity/AppxManifest.xml, Installer/Worker.cs, src/App/Identity.cs and src/App/App.xaml.cs with the approved subject. Test registration and migration on an isolated Windows machine. Review this policy and link it from the release notes.
4. Restrict the production environment to integration. Store SIGNPATH_API_TOKEN as an environment secret. Set SIGNPATH_SUBJECT, SIGNPATH_ORGANIZATION_ID, SIGNPATH_PROJECT_SLUG, SIGNPATH_POLICY_SLUG and SIGNPATH_APPROVED_SHA as environment variables. The SHA must be the full reviewed commit. Keep the signing token out of builds and pull requests.
5. Point the empty v1.0.0 release draft at the approved SHA. Run Windows release manually on integration with publish enabled. Approve the three requests individually. The workflow checks signatures, timestamps, installer properties and attestations before publishing. Review partial uploads manually before any retry.
