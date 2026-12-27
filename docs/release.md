# Publishing a release

One GitHub release carries every download - the Linux archive, deb and rpm, the Windows installer (`-setup.exe`) and portable zip,
and the macOS zip, with `.sha256` files and `SHA256SUMS` over all of them. [Release workflow](../.github/workflows/release.yml) builds
them on hosted runners only when it is started by hand, and it only ever creates a draft; publishing stays a manual step. The packaging
channels themselves (the release archive's layout, the deb, rpm, AUR and Nix recipes) are described in
[install.md](install.md#publishing-a-release-manually).

`smtool` is this repository's packaging tool. Build it with `dotnet build tools/Wayscriber.Tool -c Release` and run it as
`dotnet tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll`, as the workflow does; the commands below keep that path in `$smtool`.

[Release order](#release-order) · [What each run checks](#what-each-run-checks) · [Secrets](#secrets) · [Homebrew tap](#homebrew-tap) ·
[Winget](#winget) · [AUR package names](#aur-package-names)

## Release order

A user who installs from a release tag gets the recipes committed at that tag: the flake's `package.nix`, the AUR `PKGBUILD` and the
Homebrew cask. They pin the release's checksums, and those exist only once the release files are built, so the tag comes last. The
binaries are built from the release commit, and the tag goes on the commit after it, which changes nothing but the pinned recipes.

1. **The release commit.** In one commit, set `"version": "1.0.0"` and `"releases": "https://github.com/devmobasa/wayscriber/releases"`
   in `packaging/identity.json`. They switch together: a build before 1.0.0 that read Wayscriber's page would announce Wayscriber
   0.9 as its update, and 1.0.0 on any other page would never see the next release. `smtool package identity --tag` refuses one
   without the other, and the identity tests check the pair.

   Update the bundled entries in `src/Wayscriber.Configurator/Settings/Text/WhatsNewText.cs` from the release notes.
   Give each entry a working Settings field link. Review the English and Simplified Chinese text together.

   Check the distributions the deb supports. Debian and Ubuntu name ICU by its version, so when a new release of either has come out,
   add its `libicu` package to `PackageDependencies` and its image to `PackageInstallTest.Distributions`, both in
   `tools/Wayscriber.Tooling/Packaging/`. Without the first, the deb does not install there.

   Render the unpinned recipes again, without `--checksums`. Check the identity as the draft will, and run the native lane.

   ```sh
   dotnet build tools/Wayscriber.Tool -c Release
   smtool=tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll
   dotnet "$smtool" package aur --identity packaging/identity.json --output packaging/aur/wayscriber-bin
   dotnet "$smtool" package nix --identity packaging/identity.json --output packaging/nixpkgs/package.nix
   dotnet "$smtool" package homebrew --identity packaging/identity.json --output packaging/homebrew/wayscriber.rb
   dotnet "$smtool" package identity --identity packaging/identity.json --tag v1.0.0 --repository devmobasa/wayscriber
   tools/check-ci.sh --native
   ```

   Read the evidence of the advisory job **Compositor proofs on Sway** in the branch's latest Validate run. It starts the real overlay
   in a headless compositor, which no other check does, and a failure there does not stop the draft. CONTRIBUTING.md gives the command
   that runs a proof locally.

   Review, and push the commit to a branch of the repository that publishes the identity's release page, `devmobasa/wayscriber`,
   such as `release/1.0.0`. Do not tag it.
2. **The workflow on the default branch, once.** GitHub offers **Run workflow** only for a workflow whose file is on the repository's
   default branch, and `devmobasa/wayscriber`'s default branch, `main`, still holds Wayscriber 0.9 without `release.yml`. Before the
   first draft, commit `.github/workflows/release.yml` to `main` exactly as the release branch has it, and nothing else, directly or
   through a pull request, so that merging the release branch later brings the same file:

   ```sh
   release=$(git rev-parse HEAD)   # the release commit pushed in step 1
   git fetch https://github.com/devmobasa/wayscriber.git main
   git switch --detach FETCH_HEAD
   git checkout "$release" -- .github/workflows/release.yml
   git commit -m 'Add the release workflow'
   git push https://github.com/devmobasa/wayscriber.git HEAD:main
   git switch -
   ```

   The copy on `main` only lets GitHub offer the workflow: each run follows the `release.yml` of the branch or tag it is started from,
   which the next steps choose under **Use workflow from**. Wayscriber 0.9's `build-packages.yml` is named **Release** too; start the
   one whose file is `release.yml`. Once the first release is merged into `main` (step 7), later releases skip this step.
3. **The draft.** In the Actions tab, run **Release** (`release.yml`) from the release branch with the tag `v1.0.0` and the stage
   `draft`, or start it from a terminal with
   `gh workflow run release.yml --repo devmobasa/wayscriber --ref release/1.0.0 -f tag=v1.0.0 -f stage=draft`. It builds every
   download from the branch's newest commit, signs what its secrets allow, writes `SHA256SUMS`, renders the AUR, Nix and Homebrew
   recipes from it (workflow artifact `release-recipes`) and creates a draft release of that commit. Another run replaces the draft
   whole. Download each platform's file from the draft and try it; the notes say which downloads are unsigned.
4. **The pinned recipes.** Copy `release-recipes` into `packaging/`: `aur/wayscriber-bin/PKGBUILD` and `.SRCINFO`,
   `nixpkgs/package.nix` and `homebrew/wayscriber.rb`. Download the draft's `SHA256SUMS` and Linux archive into a folder outside
   the checkout, such as `../draft`, and check the AUR recipe against them and makepkg:

   ```sh
   smtool=tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll
   dotnet "$smtool" package aur-check --identity packaging/identity.json --input packaging/aur/wayscriber-bin \
     --checksums ../draft/SHA256SUMS --archive ../draft/wayscriber-v1.0.0-linux-x86_64.tar.gz
   ```

   Commit them alone (`git diff --stat HEAD^` lists those four files) and push the commit to the same branch.
5. **The tag.** Tag that commit and push the tag: `git tag -a v1.0.0 -m 'Wayscriber 1.0.0'`. The draft already carries the tag's
   name, so publishing it now attaches the files to that tag. Publish the draft.
6. **The channels.** Run **Release** (`release.yml`) from the tag `v1.0.0` with the tag `v1.0.0` and the stage `channels`
   (`gh workflow run release.yml --repo devmobasa/wayscriber --ref v1.0.0 -f tag=v1.0.0 -f stage=channels`). It checks that the
   release is published and that the tagged recipes are the renderings of the published `SHA256SUMS`, then updates each channel whose
   secrets are configured.
   - **Homebrew tap** - updates `Casks/wayscriber.rb` in `devmobasa/homebrew-tap` when `HOMEBREW_TAP_TOKEN` is set.
   - **APT and RPM repositories** - downloads the published deb, rpm and `SHA256SUMS`, assembles and GPG-signs the `wayscriber.com/apt`
     and `wayscriber.com/rpm` repositories and RPM packages with `smtool package repos`, uploads them as the `package-repos` workflow
     artifact, and deploys them over SSH and rsync with `smtool package deploy-repos`.
   - **AUR (`wayscriber-bin`)** - pushes the verified tagged `packaging/aur/wayscriber-bin` files with `smtool package aur-push`,
     removing any obsolete 0.9 `wayscriber-bin.install` file if present.

   APT/RPM publishing and the AUR push run only when `github.repository == 'devmobasa/wayscriber'` and that channel's required
   secrets are non-empty. Test runs on `devmobasa/SharpMarker` or any fork emit a `::notice::` and skip both channels cleanly, never
   touching `wayscriber.com` or the AUR. When a channel's secrets are absent, publish it by hand as described in step 7.
7. **The rest, before announcing.** Merge the branch into the default branch, so `nix run github:devmobasa/wayscriber` builds the
   release too. If the `AUR_*` secrets were absent, copy `PKGBUILD` and `.SRCINFO` into the AUR repository `wayscriber-bin` and push
   it by hand. If the `PACKAGE_REPO_*` secrets were absent, build and sign the repositories with `smtool package repos` and deploy
   them with `smtool package deploy-repos`. Check the feed the update check reads,
   `https://api.github.com/repos/devmobasa/wayscriber/releases/latest`, and its release-page link.

A mistake found before the tag is pushed is fixed on the branch and built again from step 3. Once the tag is pushed, the draft stage
refuses to run for it: delete the tag and the pin commit first, or release the next patch version. The archive's `manifest.json` names
the release commit and no tag, because the tag did not exist when it was built; the binaries report `1.0.0+<release commit>`, and
`git diff <release commit> v1.0.0` shows only the pinned recipes.

A recipe-only fix of a published release raises the AUR `pkgrel` and is committed after the tag; it does not move the tag. Render
it from the published `SHA256SUMS`, here downloaded into `../published`:

```sh
smtool=tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll
dotnet "$smtool" package aur --identity packaging/identity.json --checksums ../published/SHA256SUMS --release 2 \
  --output packaging/aur/wayscriber-bin
```

## What each run checks

| Stage | Check |
| --- | --- |
| draft | The tag is `v` and the release version, it does not exist yet, and this repository publishes the identity's release page |
| draft, validation | Every job of [Validate](../.github/workflows/validate.yml) runs on the release commit, as it does for a pull request; the draft needs all of them except the advisory proofs |
| draft, Linux | The archive builds from the clean release commit; `checksums.txt` lists and matches the archive, deb and rpm; the deb installs on Ubuntu 24.04, Debian 13 and Ubuntu 26.04 and the rpm on Fedora 45, each a clean container (`smtool package install-test`) |
| draft, Windows | Builds, signs (when the signing secrets exist), verifies, and ships both `<package>-v<version>-windows-x64-setup.exe` (Inno Setup per-user installer) and `<package>-v<version>-windows-x64.zip` (portable zip), with `.sha256` files; both executables start and report the release; every bundled executable and library, and the setup installer, are validly signed when the signing secrets exist (Inno Setup's generated `unins000.exe` is not separately signed); the sealed bundle installs into a private folder and its launcher starts |
| draft, macOS | The archive's extracted copy passes `codesign --verify --deep --strict`, Gatekeeper accepts a notarized app with its stapled ticket, and both executables report the release |
| draft, release | The files are exactly one release's, each archive matches its `.sha256` file, and the recipes render from `SHA256SUMS` |
| channels | The release is published, and the tagged AUR, Nix and Homebrew recipes are the renderings of its `SHA256SUMS`; then updates the Homebrew tap (`HOMEBREW_TAP_TOKEN`), and on `devmobasa/wayscriber` with matching secrets set, builds/signs/uploads the `package-repos` artifact and deploys `wayscriber.com/apt` and `wayscriber.com/rpm` (`smtool package repos`, `smtool package deploy-repos`) and pushes `packaging/aur/wayscriber-bin` to the AUR (`smtool package aur-push`, removing any obsolete 0.9 `wayscriber-bin.install`). Other repositories or missing secrets emit a `::notice::` and skip those channels cleanly |

The macOS version check runs `--version` and `-V` through a temporary link to the extracted main executable.

The macOS job also starts the extracted app twice and keeps the evidence in the workflow artifact `macos-startup`. The startup check
opens its own window and records whether it rendered a frame. The launch check (`launch/`) starts the app as a person would, with its
real panel and adapters in an isolated home, and records whether the panel became ready and the app quit cleanly. A hosted runner may
have no display that renders, so neither step fails the release; check the app on a Mac instead.

## Secrets

The workflow signs only what its secrets allow, and says in the release notes what it did not sign. Each group of secrets is all or
nothing: a job signs only when every secret of its group is set. Add them under Settings › Secrets and variables › Actions of the
repository that publishes the release. `GITHUB_TOKEN` needs no setup; the draft job asks it for write access to releases.

| Secret | What it is |
| --- | --- |
| `AZURE_TENANT_ID` | The Microsoft Entra tenant (directory) ID of the subscription that holds the Artifact Signing account |
| `AZURE_CLIENT_ID` | The application (client) ID of the app registration that signs |
| `AZURE_CLIENT_SECRET` | A client secret of that app registration |
| `ARTIFACT_SIGNING_ENDPOINT` | The account's regional endpoint, such as `https://eus.codesigning.azure.net/` |
| `ARTIFACT_SIGNING_ACCOUNT` | The Artifact Signing account's name |
| `ARTIFACT_SIGNING_PROFILE` | The name of the account's Public Trust certificate profile |
| `APPLE_CERTIFICATE_P12` | The Developer ID Application certificate with its private key, exported as `.p12` and encoded as base64 |
| `APPLE_CERTIFICATE_PASSWORD` | The password the `.p12` was exported with |
| `APPLE_SIGNING_IDENTITY` | The certificate's name as `codesign` takes it: `Developer ID Application: NAME (TEAMID)` |
| `APP_STORE_CONNECT_KEY_P8` | The text of the App Store Connect API key file `AuthKey_<KEY ID>.p8` |
| `APP_STORE_CONNECT_KEY_ID` | That key's ID |
| `APP_STORE_CONNECT_ISSUER_ID` | The issuer ID that App Store Connect shows above its API keys |
| `HOMEBREW_TAP_TOKEN` | A token that may write the tap repository's contents |
| `PACKAGE_REPO_GPG_PRIVATE_KEY_B64` | Base64-encoded ASCII-armored GPG private key that signs the APT/RPM repository metadata and RPM packages |
| `PACKAGE_REPO_GPG_PASSPHRASE` | Passphrase for the repository GPG signing key (optional when the key has no passphrase) |
| `PACKAGE_REPO_GPG_KEY_ID` | Explicit GPG key ID to sign with (optional; auto-detected from the imported secret key when unset) |
| `PACKAGE_REPO_REMOTE_HOST` | SSH host serving `wayscriber.com/apt` and `wayscriber.com/rpm` |
| `PACKAGE_REPO_REMOTE_PATH` | Remote web root directory containing the `apt` and `rpm` folders |
| `PACKAGE_REPO_REMOTE_USER` | SSH user for rsync deployment to the repository host |
| `PACKAGE_REPO_SSH_KEY` | SSH private key authorized to deploy to the repository host |
| `PACKAGE_REPO_SSH_KNOWN_HOSTS` | Verified `known_hosts` entry for the repository host (optional; falls back to `ssh-keyscan` when unset) |
| `AUR_SSH_PRIVATE_KEY` | SSH private key for the AUR maintainer account (`aur@aur.archlinux.org`) |
| `AUR_SSH_KNOWN_HOSTS` | Verified `known_hosts` entry for `aur.archlinux.org` |
| `AUR_SSH_PASSPHRASE` | Passphrase for the AUR SSH private key (optional when the key has no passphrase) |
| `AUR_GIT_USERNAME` | Git author name for automated AUR commits |
| `AUR_GIT_EMAIL` | Git author email for automated AUR commits |

**Windows: Azure Artifact Signing**, formerly Trusted Signing.

1. In an Azure subscription, register the `Microsoft.CodeSigning` resource provider and create an Artifact Signing account in a
   region it supports; its overview shows the endpoint.
2. Validate the publisher's identity in the Azure portal, on the account's Identity validation page, with the Identity Verifier role:
   an organization with its legal and tax records, or an individual where Microsoft offers that (the United States and Canada when
   this was written). Validation takes days, and the certificate names the validated publisher, so do it well before the release.
3. Create a Public Trust certificate profile from the validated identity.
4. In Microsoft Entra ID, register an application, create a client secret for it, and give its service principal the Certificate
   Profile Signer role (Artifact Signing Certificate Profile Signer) on the account.
5. Store the tenant ID, client ID, client secret, endpoint, account name and profile name as the six Windows secrets.

The signing action signs every bundled executable and library that arrives without a signature and signs `<package>-v<version>-windows-x64-setup.exe`;
the .NET runtime's files keep Microsoft's signatures. Inno Setup's generated `unins000.exe` is not separately signed. The job ships both
the Inno Setup per-user installer and the portable zip, each with its `.sha256` file for `SHA256SUMS`. SmartScreen trusts a signed
download by the publisher's reputation, which a new certificate builds over time.

**macOS: Developer ID and notarization.**

1. Join the Apple Developer Program, as an individual or an organization.
2. As the team's Account Holder, create a Developer ID Application certificate in Certificates, Identifiers & Profiles from a
   certificate signing request that Keychain Access makes, and install it.
3. In Keychain Access, export the certificate with its private key as a `.p12` with a password, and store
   `base64 -i developer-id.p12` as `APPLE_CERTIFICATE_P12` and the password as `APPLE_CERTIFICATE_PASSWORD`.
   `security find-identity -v -p codesigning` prints the identity for `APPLE_SIGNING_IDENTITY`.
4. In App Store Connect › Users and Access › Integrations › App Store Connect API, generate a team key with the Developer role, which is
   enough to notarize. Download its `.p8` file (Apple offers it once), and store its text, its key ID and the issuer ID.

The job imports the certificate into a temporary keychain that it deletes at the end. It signs every Mach-O file inside out with the
hardened runtime, a secure timestamp and one entitlement, `com.apple.security.cs.allow-jit`, which the .NET runtime's JIT compiler
needs; every bundled library is signed with the same identity, so library validation needs no exception, and the app sends no Apple
events. `notarytool` submits the app with the API key and waits for Apple's verdict, `stapler` attaches the ticket, and the extracted
archive must pass `codesign --verify --deep --strict`, `stapler validate` and `spctl --assess`. If the extracted app fails to start
under the hardened runtime, the .NET runtime needs another exception, most likely
`com.apple.security.cs.allow-unsigned-executable-memory`; add it to `packaging/macos/Wayscriber.entitlements` and its test only then.

Screen Recording permission follows the code signature: macOS keeps it for a notarized release across updates, because every release
has the same identifier (`cs.wayscriber.mac`) and team, and does not carry it over across updates of an ad-hoc build (the old switch
can stay on while capture fails until removed and re-added).

**APT and RPM repositories - `wayscriber.com`.**

The `channels` stage publishes `wayscriber.com/apt` and `wayscriber.com/rpm` only when `github.repository == 'devmobasa/wayscriber'`
and the required `PACKAGE_REPO_*` secrets are set (`PACKAGE_REPO_GPG_PASSPHRASE` and `PACKAGE_REPO_GPG_KEY_ID` are optional).

1. Export the ASCII-armored GPG private key that signs the repository metadata and RPM packages, base64-encode it, and store it as
   `PACKAGE_REPO_GPG_PRIVATE_KEY_B64`. Add `PACKAGE_REPO_GPG_PASSPHRASE` if the key is passphrase-protected, and
   `PACKAGE_REPO_GPG_KEY_ID` only if you want to pin a specific key ID instead of auto-detecting it from the imported secret key.
2. Store the SSH deployment host, remote web root (the directory containing `apt` and `rpm`), SSH user and authorized private key in
   `PACKAGE_REPO_REMOTE_HOST`, `PACKAGE_REPO_REMOTE_PATH`, `PACKAGE_REPO_REMOTE_USER` and `PACKAGE_REPO_SSH_KEY`. Optionally set
   `PACKAGE_REPO_SSH_KNOWN_HOSTS` to a pinned `known_hosts` entry for the host (when unset, `deploy-repos` falls back to `ssh-keyscan`).

On `devmobasa/SharpMarker` or any fork, or when any required secret is missing, the workflow emits a `::notice::` and skips publishing
without touching `wayscriber.com`.

`smtool package repos` requires GPG signing by default (pass `--allow-unsigned` for local testing without a key), and
`smtool package deploy-repos` refuses unsigned or incomplete repository trees. To publish by hand, install `apt-utils`, `createrepo_c`,
`rpm`, `gpg`, `rsync` and `ssh`, export `PACKAGE_REPO_GPG_PRIVATE_KEY_B64` (plus optional `PACKAGE_REPO_GPG_PASSPHRASE` and
`PACKAGE_REPO_GPG_KEY_ID`) for `smtool package repos`, and export `PACKAGE_REPO_REMOTE_HOST`, `PACKAGE_REPO_REMOTE_PATH`,
`PACKAGE_REPO_REMOTE_USER`, `PACKAGE_REPO_SSH_KEY` (plus optional `PACKAGE_REPO_SSH_KNOWN_HOSTS`) for `smtool package deploy-repos`.

**AUR - `wayscriber-bin`.**

The `channels` stage pushes `packaging/aur/wayscriber-bin` to the AUR only when `github.repository == 'devmobasa/wayscriber'` and the
required `AUR_*` secrets are set (`AUR_SSH_PASSPHRASE` is optional).

1. Store the SSH private key for the `aur@aur.archlinux.org` maintainer account in `AUR_SSH_PRIVATE_KEY`, and add
   `AUR_SSH_PASSPHRASE` if it is passphrase-protected.
2. Store a verified `known_hosts` entry for `aur.archlinux.org` in `AUR_SSH_KNOWN_HOSTS`.
3. Store the commit author name and email in `AUR_GIT_USERNAME` and `AUR_GIT_EMAIL`.

The automated push removes any obsolete 0.9 `wayscriber-bin.install` file if present. On `devmobasa/SharpMarker` or any fork, or when
any required secret is missing, the workflow emits a `::notice::` and skips the push without touching the AUR. To push by hand, copy
`PKGBUILD` and `.SRCINFO` from `packaging/aur/wayscriber-bin` into the `wayscriber-bin` AUR repository and push.

## Homebrew tap

The cask goes to the owner's tap first; the official `homebrew/cask` list takes casks only once the app is signed, notarized and
notable. One-time setup:

1. Create the public repository `devmobasa/homebrew-tap` with a `Casks` folder; the `homebrew-` prefix lets users name it
   `devmobasa/tap`.
2. Create a fine-grained personal access token that may only read and write the contents of that repository, and store it as
   `HOMEBREW_TAP_TOKEN`. Without it, the channels stage only says that it skipped the tap; copy `packaging/homebrew/wayscriber.rb` from
   the tag to `Casks/wayscriber.rb` by hand then.
3. After the first channels run, check the cask on a Mac:

   ```sh
   brew tap devmobasa/tap
   brew audit --cask --strict --online devmobasa/tap/wayscriber
   brew install --cask devmobasa/tap/wayscriber
   ```

Users install with `brew install --cask devmobasa/tap/wayscriber` and upgrade with `brew upgrade`. A cask of an unsigned build carries
caveats on opening it past Gatekeeper, because Homebrew no longer opens a way around it.

## Winget

The Windows installer `<package>-v<version>-windows-x64-setup.exe` can be submitted to `microsoft/winget-pkgs` under the package ID
`devmobasa.Wayscriber`.

Run the one-time initial submission after a release is published.

```powershell
wingetcreate new https://github.com/devmobasa/wayscriber/releases/download/v<version>/wayscriber-v<version>-windows-x64-setup.exe
```

When prompted by `wingetcreate`, set the package identifier to `devmobasa.Wayscriber`, confirm `InstallerType: inno` and `Scope: user`,
and submit the pull request to `microsoft/winget-pkgs`. Inno Setup handles silent installation and upgrade switches natively.

For future releases, update the manifest with `wingetcreate`.

```powershell
wingetcreate update devmobasa.Wayscriber --version <version> --urls https://github.com/devmobasa/wayscriber/releases/download/v<version>/wayscriber-v<version>-windows-x64-setup.exe --submit
```

Once the initial pull request is merged into `microsoft/winget-pkgs`, subsequent release updates can be automated with `winget-releaser`.

## AUR package names

The three AUR packages named `wayscriber` are Wayscriber 0.9's (0.9.32 in November 2026), and pushing to them needs their AUR
maintainer's account or co-maintainership:

| AUR package | Today | At 1.0 |
| --- | --- | --- |
| `wayscriber-bin` | Wayscriber 0.9's prebuilt binaries | Pushing the 1.0.0 recipe replaces it; 1.0.0 is newer than 0.9.x, so AUR helpers upgrade to it |
| `wayscriber` | Wayscriber 0.9, built from its Rust source | Unchanged: this project offers no source-built AUR package, so `yay -S wayscriber` still builds 0.9 |
| `wayscriber-configurator` | Wayscriber 0.9's GTK Configurator | `wayscriber-bin` provides and conflicts with it, so installing 1.0 removes it |

Until a source-built package replaces `wayscriber`, or the AUR merges it into `wayscriber-bin` at its maintainer's request, the
documentation names only `wayscriber-bin` for Wayscriber 1.0.
