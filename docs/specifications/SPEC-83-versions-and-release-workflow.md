# SPEC-83: Shared version and release workflow

## Requirement

The backend, the web client and the Management application always carry one version. A label on a pull request chooses the next version, and merging that pull request makes the git tag and the GitHub release. The process follows the one of [markdown-toolbar-actions](https://github.com/LoZeno/markdown-toolbar-actions).

Requested by the user on 2027-01-01.

## One version

- `Directory.Build.props` stays the only place of the version, as [WEBFORM-37](legacy-features/webforms/WEBFORM-37-about.md) decided. Every .NET project inherits it, and the web client build reads it. No `VERSION` file is added.
- The `version` in `Frontend/package.json` stays `0.0.0`: the package is private and nothing reads it.
- A CI check fails when a project file sets a version of its own, and when the built programs do not all report the version of `Directory.Build.props`.
- A release always contains all three applications, even when only one changed.
- The Management application warns when it connects to a backend of another version, as the web client already does on its About page. Every release can then tell when a computer was forgotten in an update.

## Version labels

Versions follow semantic versioning. A release candidate is written `1.0.0-rc.1`, so that `rc.10` sorts after `rc.2`.

| Labels | Base version | Result |
| --- | --- | --- |
| `release:patch` | `1.0.0` | `1.0.1` |
| `release:minor` | `1.0.0` | `1.1.0` |
| `release:major` | `0.1.0` | `1.0.0` |
| `release:major` and `release:rc` | `0.1.0` | `1.0.0-rc.1` |
| `release:rc` | `1.0.0-rc.1` | `1.0.0-rc.2` |
| `release:final` | `1.0.0-rc.2` | `1.0.0` |
| `release:patch`, `release:minor` or `release:major`, with or without `release:rc` | `1.0.0-rc.1` | refused |
| `release:final` | `1.0.0` | refused |

- `release:rc` also combines with `release:minor` and `release:patch`. Without a size label it needs a base version that is already a release candidate.
- While the base version is a release candidate, only `release:rc` alone and `release:final` are valid. A size label fails the check with a message that names those two, so no final version can be skipped.
- Labels that were valid can stop being so after another release, such as a second `release:final`. That pull request then fails the check, keeps its version line as it is, and waits for other labels.
- Any other combination fails the check, with a message that lists the valid ones.
- The workflow commits the new version to the pull request's branch. Removing the labels puts the base version back. Without a release label a pull request changes no version.
- A labelled pull request cannot be merged while the version on `master` has no tag, `0.1.0` excepted: the label check fails, and says to wait for that release, or to fix or retry it. A failed version is therefore never skipped.
- The label check is a required check of `master`. It runs on every pull request, and again when labels change, and compares the version the merge would give. Without a release label it must equal the version on `master`, except when it puts a wrong version back as described below; with labels it must equal the one worked out from them. A version edited by hand, or left behind after a label was removed, therefore cannot be merged.
- A check that was green can become wrong when another labelled pull request is merged. `master` therefore keeps its rule that a branch must be up to date before it is merged, and this check depends on that rule: updating the branch runs the check again. The workflow also runs it on every open labelled pull request as soon as a push to `master` carries a version without a tag, before it builds the release, so the pull request shows at once that it has to wait.
- On 2027-01-01 the maintainer's account can bypass every rule of `master`, and uses that to merge without the approval of another person. The user decided the same day to keep it so. The bypass can skip this check too, so "cannot be merged" in this file means: not without the bypass. The README tells the maintainer to look at the label check before using it.
- As a guard for that case, the release workflow checks where the version came from before it builds anything. It finds the merged pull request that last changed the version line on `master`. The labels of that pull request must give this version from the one before it, and the one before it must have a tag, `0.1.0` excepted. When all this fits, the version is released, whichever later merge or manual start began the run. Otherwise, or when no pull request made the change, nothing is released.
- The failed run says how to put it right. When only the labels were wrong, a maintainer corrects them on that merged pull request and starts the workflow by hand. When the version is wrong, a pull request without a release label puts back the last released version, or `0.1.0` before the first release. The label check accepts that change only while the version on `master` has no tag and does not pass the guard.
- On a pull request from a fork the workflow cannot commit the version. With a release label, the check fails there and says that a maintainer must move the change to a branch of this repository. Without one, the pull request is checked like any other.
- When a release is published, the workflow works out the version of every open labelled pull request again. Two pull requests labelled `release:patch` on `1.0.0` then become `1.0.1` and `1.0.2`, instead of both becoming `1.0.1`. It first merges `master` into the branch, taking `master`'s version line, and then commits the new version; otherwise the two changes to that line would conflict. When other files conflict, it leaves the branch as it is and says so on the pull request.
- After every published release it also runs the label check again on every open labelled pull request, even when nothing was committed there. A check that failed only because that release was not out yet then passes without a new commit.
- A push made by a workflow starts no other workflow, so this one starts the checks on the version commit itself. `ci.yml` needs a manual trigger for that.

## Release on merge

- A push to `master` releases when no tag `v<version>` exists for the version it carries. `0.1.0`, the version before the first release, is left out by name.
- The missing tag decides, not the change of version in that push. A release that failed after its merge is therefore tried again by the next merge, which has no release label, such as the one that fixes it. A maintainer can also start the workflow by hand for the version on `master`.
- When a merged pull request has a release label but its version already has a tag, the run fails and says so. A labelled merge never ends without a release in silence.
- Only one release runs at a time.
- The workflow builds and tests the files of [SPEC-16](SPEC-16-ci-build-and-packaging.md) first. Only when all of them pass does it prepare the release.
- The release is prepared as a draft, gets all its files and a file of SHA-256 checksums, and is then published. Publishing the draft is what makes the tag, on the commit that was built, so no failure before it leaves a tag behind. A new run replaces a leftover draft of the same version. A failed run leaves no public release and can be run again.
- A version with `-rc.` is marked as a pre-release on GitHub.
- The release page lists the merged pull requests, which file to choose for each computer, how to check the checksums, and the known limits of the release.
- Jobs get only the rights they need, and other people's actions are pinned to a commit.

## Acceptance criteria

- Every row of the label table gives its result, and every other combination fails clearly.
- Merging a pull request without a release label makes no tag and no release when the version on `master` is already released.
- A pull request without a release label that changes the version cannot be merged, unless it puts back a version that the guard refuses.
- A version that the guard refuses is not released by any later merge either.
- After a failed release is fixed by a later pull request without a label, the same version is released.
- After a failed release, a labelled pull request cannot be merged until that version is released.
- After a failed upload, the next run releases the same version, with one tag and one release.
- Two open pull requests with the same label give two versions and two releases, whatever their order, as long as the label is still valid after the first release. Otherwise the second fails the check and says why.
- Merging a labelled one makes exactly one tag and one release, with all files attached.
- A failed build of any platform stops the whole release.
- The About page and the three programs show the released version.
- A Management application and a backend of different versions give a warning that names both versions, in English and Italian.

## Verification

- Unit tests cover the version script: the table, removed labels, a version edited without a label, a version that does not fit its labels, one whose previous version was never released, putting a wrong version back, the first release, invalid combinations, a size label on a release candidate, and invalid base versions.
- The workflow is tried on a fork or a scratch repository before the first real release, including a failed release that a later pull request fixes, a failed upload followed by a successful run, a labelled pull request during a failed release, one labelled while a release runs and merged after it without being touched, a second labelled pull request that was already green when the first was merged and cannot be merged before the release ends, a merge with the bypass of a version that does not fit its labels, which must release nothing, also after a later merge without a label, until a pull request puts the version back, and two labelled pull requests open together, where the second can be merged without editing anything by hand. The handoff links the runs.
- The README explains to maintainers how to make a release.
