# Contributing to Wayscriber

Wayscriber is shared as a gift exchange, not a contract: requests and pull requests are welcome, but there is no guaranteed timeline or
support obligation. The [principles](https://wayscriber.com/docs/ethos/gift-exchange.html) explain what that means.

- **Questions** and "is this expected?" go to [Discussions](https://github.com/devmobasa/wayscriber/discussions).
- **Bugs and feature requests** go to [issues](https://github.com/devmobasa/wayscriber/issues/new/choose); the forms ask for what
  helps.
- **Security problems** are reported privately, as [SECURITY.md](SECURITY.md) explains.
- **Bigger changes:** open an issue or a discussion first, so we can agree on the approach before you spend the time.

## Set up

- The .NET SDK that [global.json](global.json) pins (11.0.100). If you do not have it, on Linux `./build.sh --development` downloads it
  into `.dotnet/` after checking its SHA-512; put that folder first on `PATH` to use it for the commands below.
- On Linux, the packages that [docs/install.md](docs/install.md#building-from-source) lists: Clang and zlib for Native AOT,
  fontconfig, and `wl-clipboard`.

| Folder | What it holds |
| --- | --- |
| `src/` | The Linux app (`Wayscriber.App`), the macOS app (`Wayscriber.App.Mac`), the Windows app (`Wayscriber.App.Windows`, `Wayscriber.WindowsLauncher`), the shared desktop host (`Wayscriber.Desktop`), the Settings app (`Wayscriber.Configurator`), and the libraries they share: domain, interaction, rendering, services, hosting, platform and config |
| `tests/` | One test project per library and host, a second one for the Settings tests that walk every page (`Wayscriber.Configurator.Layout.Tests`), plus architecture tests that check project references, file sizes and the code style rules |
| `tools/` | `smtool` (packaging, release and install tasks), `Wayscriber.AotChecks`, the code style analyzers and the local CI lane |
| `vendor/` | Vendored sources, kept unchanged |

## Build, test and try it

```sh
dotnet build Wayscriber.slnx -c Release -warnaserror
tools/check-ci.sh --fast      # fast gate - Release build, architecture tests, i18n inventory, formatting and whitespace
tools/check-ci.sh             # full local CI lane; add --native for the Native AOT publishes and CLI checks
./install-local.sh            # install your build as ~/.local/bin/wayscriber, keeping the previous one for rollback
./build.sh --development      # build the Linux release archive, as the release workflow does
```

CI runs the same lane on every pull request, and the macOS and Windows jobs build and test the solution there. All of them must pass.
A push to `main` runs it too, unless the pull request it came from already passed with the same files.
[tests/known-failures.md](tests/known-failures.md) lists the tests that still fail on macOS or Windows; those run in a step that does not
decide the job. Tests that need Linux by design carry the `Linux` category.

One job is advisory. **Compositor proofs on Sway** runs the real overlay in a headless compositor and keeps its evidence as an artifact.
Read it when your change touches the overlay window, input or monitors. To run the same proofs yourself, build the Sway image and the
diagnostics app as [the compositor notes](tools/Wayscriber.Proofs/Compositors/README.md) describe, then:

```sh
dotnet tools/Wayscriber.Proofs/bin/Release/net11.0/smproof.dll demo monitors --compositor sway \
  --output artifacts/sway-monitors --app "$PWD/src/Wayscriber.App/bin/Release/net11.0/Wayscriber.App.dll"
```

## How the code is written

[AGENTS.md](AGENTS.md) is the style guide for people and coding agents alike. The build enforces most of it:

- Braces on every block, a blank line between members and after each block, and lines of at most 160 characters. Run
  `dotnet format whitespace` before you commit; it does not wrap lines for you.
- Methods read as short named steps. Named constants for values that several places must agree on or whose meaning does not show, not for
  a name that only repeats its value. Files of at most 500 lines; class budgets are checked by `SourceSizeTests`.
- Text that users see lives in the English and Simplified Chinese catalogues; the text inventory checks that both have it.
- Caches, partial repaints and anything that can show what lies beneath a redaction have generated tests, as AGENTS.md describes.
- [Generated tests](.github/workflows/generated-tests.yml) runs them for longer once a week and is not a required check. The comment at its
  top says how to repeat a failure.
- New repository tools are C# file-based apps (`dotnet run --file`), not Python.

## Pull requests

- One topic per pull request, in commits that each make sense on their own.
- Say what changes and why, and how you tested it. Screenshots or a short recording help for anything visible.
- Update the docs when behaviour changes, in [docs/](docs/README.md) and in both READMEs where they describe it.
- Never commit secrets, local settings or build output.

By contributing, you agree that your contribution is licensed under the [MIT License](LICENSE).
