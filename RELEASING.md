# Releasing Vanish on GitHub

This guide covers the [Envesko edition](README.md). The [uMod patch](docs/UMOD.md) goes to the original maintainer for a separate decision. Neither workflow connects to a game server.

## Choose the right action

| GitHub Actions workflow | When it runs | What it produces |
| --- | --- | --- |
| Check and package Vanish | Pull request to `development` or `master`, or a manual run with a blank tag | A downloadable `vanish` artifact for review |
| Check and package Vanish | Manual run on `master` with an approved, existing tag | The artifact and a GitHub release draft with three attachments |
| Prepare uMod patch | Manual run on the reviewed revision | A `vanish-umod` artifact with a separate source file, diff, [forum post](docs/SUPPORT.md) and maintainer summary |

Manual runs become available once the workflow exists on the default branch. GitHub requires write access to [run a workflow manually](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow). The check and patch jobs have read-only repository permissions. Only the draft job requests write access to contents. No uMod, Steam or RCON credentials are needed.

## Check the candidate

1. Confirm the version in `Vanish.cs` and the [changelog](CHANGELOG.md). Keep the MIT notice in the standalone file. Compare against [the latest upstream release](https://umod.org/plugins/vanish/updates) before maintaining a separate fix.
2. Follow the [contributor checks](CONTRIBUTING.md#run-the-checks), including full compilation. Run `python tools/package.py v2.1.7` for this candidate. A different tag must fail.
3. After review and approval, merge the feature into `development`. Fetch the remote branches and compare `git diff origin/master...origin/development`. Review the complete release diff before the separate promotion from `development` to `master`.
4. In Actions, run Check and package Vanish on the selected revision with `draft_tag` empty. Download `vanish` from the completed run. Verify the three files below and test that exact `Vanish.cs` on a [private server](CONTRIBUTING.md#test-on-a-private-server). Repeat affected checks if the candidate changes.

## Draft a release

After the approved promotion, confirm that the reviewed commit is the current remote `master`. The example uses `v2.1.7`. Substitute the intended version for a future release.

```bash
git fetch origin --tags
git log -1 --oneline origin/master
git tag --list v2.1.7
```

Creating and pushing a tag makes it visible to others. Only after tag approval, and only if the tag is absent, run the following.

```bash
git tag -a v2.1.7 origin/master -m "Vanish 2.1.7 for Rust"
git push origin refs/tags/v2.1.7
```

If the tag already exists, check its commit. Stop on a mismatch. Never move a published tag to work around a failed check.

1. Choose Actions > Check and package Vanish > Run workflow.
2. Select `master` and enter `v2.1.7` in `draft_tag`. The workflow checks that the tag matches the source version and the selected commit.
3. Open the draft in Releases. Check that the assets include the standalone `Vanish.cs`, ZIP and checksums. Keep the credit for Whispers88 and Wulf. Add the verified Rust and Oxide versions, test results and remaining limitations to the release notes.

The draft step uses [GitHub CLI](https://cli.github.com/manual/gh_release_create) with an existing tag. If an upload fails, inspect the draft before retrying. The workflow does not replace existing assets or publish the draft.

## Verify and publish

Download `Vanish.cs`, `Vanish-2.1.7.zip` and `SHA256SUMS` into one directory. Compare both hashes with the check job summary. On Linux run the following in that directory.

```bash
sha256sum --check SHA256SUMS
unzip -p Vanish-2.1.7.zip Vanish.cs | cmp - Vanish.cs
```

The ZIP contains the plugin, documentation, artwork and license. Only `Vanish.cs` goes in `oxide/plugins/`. Confirm no game libraries, player files or server configuration appear in the archive.

Publish the draft only after release approval. For a stable release, confirm GitHub marks it as the latest release. Download `Vanish.cs` from the [README](README.md) and verify it against the published checksum. The [latest asset link](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases) requires the filename `Vanish.cs`. Each release also links to its own version of the file.

A public release does not install the plugin, update a website or submit a patch to uMod. For an installed copy, follow the [rollback instructions](README.md#troubleshooting) if needed.
