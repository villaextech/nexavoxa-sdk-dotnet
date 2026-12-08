# Releasing

The library publishes to [nuget.org](https://www.nuget.org/packages/NexaVoxa) from GitHub Actions
when a tag `vX.Y.Z` is pushed: the tag runs `publish.yml`. No API key is stored: nuget.org trusts
this repository's workflow through OpenID Connect ("trusted publishing") and hands it a key that
lasts one hour. Each release also carries a GitHub build provenance attestation that links the
`.nupkg` to the run that built it.

The publish workflow refuses a tag whose commit is not on `main`, and a tag that does not match
`<Version>` in `src/NexaVoxa/NexaVoxa.csproj`. Its `build` job runs every check and packs once; the
`publish` job, which alone can get a nuget.org key, only downloads those exact files, attests them
and pushes them. It never checks out or builds the code.

## One-time setup

### 1. The GitHub repository

- Create `villaextech/nexavoxa-sdk-dotnet`, public, with `main` as the default branch, and push
  this folder to it.
- Protect `main`: pull requests only, with the checks from `ci.yml` required.
- Settings → Environments: create `nuget`. In it:
  - Required reviewers: at least one maintainer, so every publish waits for a click.
  - Deployment branches and tags → Selected: add a tag rule, `v*`.
- Settings → Secrets and variables → Actions → New repository secret: `NUGET_USER`, the
  nuget.org **profile name** (not the email address) of the account that owns the policy below.
  It is not a password; it tells nuget.org whose trusted-publishing policy to use.
- Optional: a tag ruleset so only maintainers can create `v*` tags.

### 2. nuget.org

1. Sign in to nuget.org, with two-factor authentication on. Recommended: create a nuget.org
   **organization** (for example `NexaVoxa`) and add a second person, so the package is not tied
   to one account.
2. Your user name → **Trusted Publishing** → add a policy:
   - Owner: the organization (or your account);
   - Repository Owner: `villaextech`;
   - Repository: `nexavoxa-sdk-dotnet`;
   - Workflow File: `publish.yml`;
   - Environment: `nuget`.
3. **Push the first tag (`v0.1.0`) within 7 days.** A new policy is temporarily active for 7 days
   until its first publish, then becomes permanent. If the window passes, restart it from the
   same page.
4. Optional: reserve the `NexaVoxa.*` ID prefix (email account@nuget.org). It gives the package
   the "verified owner" tick.

If nuget.org refuses the very first push of the new package ID through trusted publishing, upload
the exact `.nupkg` (and `.snupkg`) from the publish run's `nuget-package` artifact once, by hand,
at nuget.org → Upload, as the policy's owner. Every later release then publishes from the workflow.

## Each release

1. On a branch, set the new `<Version>` in `src/NexaVoxa/NexaVoxa.csproj` and
   `Constants.LibraryVersion` in `src/NexaVoxa/Core/Constants.cs` (a test checks they agree).
2. Add the release to `CHANGELOG.md`, with the date.
3. Open a pull request to `main`. Merge it once the checks pass.
4. Tag the merge commit on `main` and push the tag:

   ```sh
   git switch main && git pull
   git tag vX.Y.Z
   git push origin vX.Y.Z
   ```

5. In the Actions tab, open the publish run. The `build` job runs every check. Approve the
   `publish` job when it asks (that is the environment's reviewer step).
6. Check the package page on nuget.org (the new version, its symbols and SourceLink), and the
   attestation:

   ```sh
   gh attestation verify NexaVoxa.X.Y.Z.nupkg --repo villaextech/nexavoxa-sdk-dotnet
   ```

A published version can never be replaced on nuget.org (it can only be unlisted). If a release is
wrong, fix it and release the next patch version.

## When the API changes

`spec/openapi.json` is a copy of the API's public OpenAPI document, the same file the Python and
Node.js libraries carry. The contract tests (`tests/NexaVoxa.Tests/ContractTests.cs`) fail when
the document has an operation the library does not cover, or a request field a body class does
not send, so a new API operation cannot ship without a library update.

1. Replace `spec/openapi.json` with the current document.
2. Run the tests. When a contract test fails, add the missing operation or field to the library,
   with tests, before releasing.
3. The Python and Node.js libraries keep their own copies of the document: update them too.
