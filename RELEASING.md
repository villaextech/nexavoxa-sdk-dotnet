# Releasing

The library publishes to [nuget.org](https://www.nuget.org/packages/NexaVoxa) from GitHub Actions
when a tag `vX.Y.Z` is pushed: the tag runs `.github/workflows/publish.yml`. No API key is stored:
nuget.org trusts this repository's workflow through OpenID Connect ("trusted publishing") and
hands it a key that lasts one hour. Each release also carries GitHub build provenance
attestations for the `.nupkg`, the `.snupkg` and the DLLs inside the package.

## What the publish workflow does

Four jobs. Only the last one can get a nuget.org key, and it builds nothing.

1. **`pack`** (no OpenID Connect token) checks that:
   - the tag's commit is on `main`;
   - the tag is `v` + `<Version>` in `src/NexaVoxa/NexaVoxa.csproj`;
   - `CHANGELOG.md` has a dated heading for that version: `## X.Y.Z - YYYY-MM-DD`.

   It then restores only the library (its one dependency, System.Text.Json, at the exact version
   the project names) and packs the `.nupkg` and `.snupkg` once, with package validation. The
   files are uploaded as the run's `nuget-package` artifact (kept 90 days). Their SHA-256 is
   printed in the job's log and passed on as a job output. No test package, and no code but the
   library's own, runs in this job.
2. **`test`** (Ubuntu) runs every check: build with warnings as errors, `dotnet format`, and the
   tests on net8.0 and net10.0. It then installs that same artifact in a new console app and runs
   it (net8.0).
3. **`windows`** builds and runs the tests on .NET Framework 4.8 (net48), then installs the
   artifact and runs it on net48.
4. **`publish`** runs in the `nuget` environment, so it waits for a maintainer's approval. It
   checks nothing out and builds nothing:
   - it downloads the artifact and checks its SHA-256 against `pack`'s;
   - it takes `lib/*/NexaVoxa.dll` out of the `.nupkg` (as `dlls/NexaVoxa.<tfm>.dll`);
   - it attests the `.nupkg`, the `.snupkg` and those DLLs;
   - it gets a one-hour key with `NuGet/login`;
   - it pushes with `--skip-duplicate`, so a re-run can finish a push that half succeeded.

## One-time setup

### 1. The GitHub repository (done)

`villaextech/nexavoxa-sdk-dotnet` exists. Check that it still has the following:

- **Protected `main`:** pull requests only, with the checks from `ci.yml` required.
- **The environment `nuget`** (Settings → Environments):
  - required reviewer `mzia123` (add a second maintainer when there is one);
  - deployment branches and tags → Selected: the tag rule `v*`.

  The environment must exist before any tag is pushed. It does now.
- **The tag ruleset "Release tags: admins only".** It covers `v*`: creating, updating and deleting
  such tags is limited to admins, who bypass it. It is **required, not optional**: it is the real
  control against releasing from a commit that is not on `main`. A tag runs the
  `publish.yml` of the commit it points at. So a tag on a branch commit whose `publish.yml`
  had its "is on main" check removed would publish that branch.
- **Approving a release:** whoever approves the `nuget` environment checks first that the tagged
  commit is on `main` (the run's summary shows the commit; `git branch -r --contains <sha>` lists
  `origin/main`).
- **The repository secret `NUGET_USER`** (Settings → Secrets and variables → Actions). It is the
  nuget.org user name (profile name, not the email address) of the **person who created** the
  trusted-publishing policy below. It is not the policy's package owner, and not the
  organization. `NuGet/login` fails with any other name. It is not a password.

### 2. nuget.org

1. **Reserve the ID prefix now.** Email account@nuget.org to reserve `NexaVoxa` for the
   `Nexavoxa` organization. Until the first version is published, anyone could take the package
   ID `NexaVoxa`. A reserved prefix also gives the package the "verified owner" tick.
2. **Turn on two-factor authentication** on the account that creates the policy. Make sure that
   account is a member of the `Nexavoxa` organization.
3. **Create the policy.** Your user name → **Trusted Publishing** → add a policy:
   - Package Owner: the `Nexavoxa` organization;
   - Repository Owner: `villaextech`;
   - Repository: `nexavoxa-sdk-dotnet`;
   - Workflow File: `publish.yml`;
   - Environment: `nuget`;
   - Scopes: tick only Push → **"Push new packages and package versions"**. The first release
     creates the package, so "new packages" is needed. Leave Unlist/relist and Stage unticked;
   - Glob pattern: `NexaVoxa`.
4. **Then set `NUGET_USER`** to the user name of the person who created the policy (see above).
5. **Push the first tag (`v0.1.0`) within 7 days.** A new policy can start out temporarily active
   for 7 days until its first use. That applies mostly to private repositories, and this one is
   public, but tag within the week anyway. If a policy shows as inactive, restart it from the
   same page.

**Who owns the policy:** the policy belongs to the person who created it. If that person leaves the
`Nexavoxa` organization, the policy goes inactive and releases fail at `NuGet/login`. A second
maintainer should create their own policy, the same way. If `NUGET_USER` then names that person,
releases go on working.

**If nuget.org refuses the first push** of the new package ID through trusted publishing:
1. Download the run's `nuget-package` artifact.
2. Check each file's SHA-256 (`sha256sum`, or `Get-FileHash` in PowerShell) against the ones
   printed in the `pack` job's log.
3. Upload that exact `.nupkg` (and then the `.snupkg`) once, by hand, at nuget.org → Upload, as an
   owner in the `Nexavoxa` organization.

Every later release then publishes from the workflow.

## Each release

1. On a branch:
   - set the new `<Version>` in `src/NexaVoxa/NexaVoxa.csproj`;
   - set `Constants.LibraryVersion` in `src/NexaVoxa/Core/Constants.cs` to the same version (a
     test checks that they agree).
2. In `CHANGELOG.md`, turn `## X.Y.Z - Unreleased` into `## X.Y.Z - YYYY-MM-DD`, with the release
   date. The `pack` job refuses a release without a dated heading.
3. Open a pull request to `main`. Merge it once the checks pass.
4. Tag the merge commit on `main` and push the tag (an admin, as the ruleset requires):

   ```sh
   git switch main && git pull
   git tag vX.Y.Z
   git push origin vX.Y.Z
   ```

5. In the Actions tab, open the publish run. When `pack`, `test` and `windows` have passed, check
   that the commit is on `main`, then approve the `publish` job.
6. Check the package page on nuget.org: the new version, its symbols and SourceLink. Then verify
   the release (below).

A published version can never be replaced on nuget.org; it can only be unlisted. If a release is
wrong, fix it and release the next patch version.

### The assembly version

`<AssemblyVersion>` is worked out from `<Version>` in `NexaVoxa.csproj`; do not set it by hand. It
changes only with a minor release while the version is 0.x, and only with a major release from
1.0:

| Version | Assembly version |
|---|---|
| 0.1.0, 0.1.1, 0.1.9 | 0.1.0.0 |
| 0.2.0 | 0.2.0.0 |
| 1.0.0, 1.4.2 | 1.0.0.0 |

So a patch release (and, from 1.0, a minor one) can replace the previous version under
strong-named and .NET Framework apps without a binding redirect. Bump the minor version (while
0.x) or the major version whenever a release changes the library's public interface. The file
version and the informational version always carry the whole version.

### Verifying a release

nuget.org signs every package it receives. A `.nupkg` downloaded from nuget.org therefore has a
different SHA-256 from the one the workflow pushed, and `gh attestation verify` on it fails. The
DLLs inside it are unchanged, so verify those:

```sh
mkdir nexavoxa && cd nexavoxa
curl -sSLo nexavoxa.nupkg https://www.nuget.org/api/v2/package/NexaVoxa/X.Y.Z
unzip -q nexavoxa.nupkg 'lib/*'
gh attestation verify lib/net8.0/NexaVoxa.dll --repo villaextech/nexavoxa-sdk-dotnet
gh attestation verify lib/netstandard2.0/NexaVoxa.dll --repo villaextech/nexavoxa-sdk-dotnet
```

Or verify the exact files the workflow pushed, from the run's `nuget-package` artifact (kept 90
days):

```sh
gh run download <run-id> --repo villaextech/nexavoxa-sdk-dotnet --name nuget-package --dir nuget-package
gh attestation verify nuget-package/NexaVoxa.X.Y.Z.nupkg --repo villaextech/nexavoxa-sdk-dotnet
```

## When the API changes

`spec/openapi.json` is a copy of the API's public OpenAPI document, the same file the Python and
Node.js libraries carry. The contract tests (`tests/NexaVoxa.Tests/ContractTests.cs`) fail when
the document has an operation the library does not cover, or a request field a body class does
not send. So a new API operation cannot ship without a library update.

1. Replace `spec/openapi.json` with the current document.
2. Run the tests. When a contract test fails, add the missing operation or field to the library,
   with tests, before releasing.
3. The Python and Node.js libraries keep their own copies of the document: update them too.

Every day, `.github/workflows/spec-drift.yml` compares `spec/openapi.json` with the document the
live API serves. When they differ, it opens one issue, "The live API's spec differs from
spec/openapi.json", that lists the operations and schemas that changed. It updates that issue
each day, and closes it when the copies match again. GitHub switches scheduled workflows off after
60 days without activity in a public repository; if that happens, switch it back on in the Actions
tab. Run it by hand there too ("Run workflow") after an API release.
