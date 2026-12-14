# Security policy

## Supported versions

The latest Wayscriber 1.x release receives security fixes. Wayscriber 0.9 is the earlier Rust version; the 1.0 release notes say how
long it still receives them.

## Reporting a vulnerability

Please report it privately, not in a public issue: on GitHub, open **Security › Report a vulnerability**
([direct link](https://github.com/devmobasa/wayscriber/security/advisories/new)). If you cannot use GitHub,
[wayscriber.com/report](https://wayscriber.com/report) lists the other ways to reach the project.

Include the version (`wayscriber --version`), your system and desktop, what an attacker can do, and the steps to show it. A small
example file or configuration helps. Please do not include screenshots or recordings of real content.

There is no fixed response time (see [CONTRIBUTING.md](CONTRIBUTING.md)), but security reports come first. You will hear back when
the report has been read, and again when a fix is released. Tell us if you want to be credited.

## What counts

For example: content that a Secure or Black-out redaction should hide appearing in an export, a copy, a capture or recognized text;
files written outside the folders the configuration names; the 0.9 import writing through a link; or a crafted `.wayscriber` file,
configuration or clipboard content that crashes the app or runs code.
