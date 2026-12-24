# Releasing

[Deutsch](../de/releasing.md) | [All guides](../../README.md#guides)

This page is for the owner of the repository. You make a release on GitHub, and GitHub tests the packages and sends them
to nuget.org. No password or key for nuget.org is stored on GitHub.

## Set up once

### On nuget.org

1. Sign in to [nuget.org](https://www.nuget.org) with the account that will own the packages.
2. Click your user name, then **Trusted Publishing**.
3. Add a policy with these values:

| Field | Value |
| --- | --- |
| Policy name | any name, for example `GitHub release` |
| Package owner | your account, or your organisation on nuget.org |
| Repository Owner | the part of the GitHub address before the slash |
| Repository | the part of the GitHub address after the slash |
| Workflow File | `build.yml`, without a folder |
| Environment | leave it empty |

4. If the page asks for the scope, allow new packages and new versions.
5. If the page says that the policy is active for 7 days only, make the first release within that time. After that it stays
   active. You can start the 7 days again on the same page.

### On GitHub

1. Open the repository and click **Settings**.
2. Go to **Actions**, **General**, **Workflow permissions**.
3. Tick **Allow GitHub Actions to create and approve pull requests**, and save. The weekly job needs this for rule updates. It
   never merges.
4. Find the setting for **Private vulnerability reporting** and switch it on. `SECURITY.md` sends people there.
5. Go to **Secrets and variables**, **Actions**, and open the tab **Variables**.
6. Add the variable `NUGET_USER`. The value is your profile name on nuget.org, not your e-mail address.
7. Add the variable `PUBLISH_TO_NUGET` with the value `true`. This is the switch. Without it, a release is tested but not
   published.

## For each release

1. Choose the version. `0.2.0` is a normal version. `0.2.0-preview.1` is a preview.
2. Change the version in all files. This command does it:

```bash
eng/set-version.sh 0.2.0
```

3. Commit the change and merge it into the main branch.
4. Open the tab **Actions** and wait until the run **Build** for the main branch is green.
5. Open **Releases** and click **Draft a new release**.
6. Type the tag: a `v` and the version, for example `v0.2.0`. Choose **Create new tag on publish**.
7. Write what is new. Name new rule versions, because they can change results.
8. For a preview, tick **Set as a pre-release**. For a normal version, leave it empty.
9. Click **Publish release**.
10. Open **Actions** and watch the run **Build**. It tests everything again and then publishes.
11. Look at your packages on nuget.org. A new version can take some minutes to appear.

A version on nuget.org cannot be replaced or deleted. You can only hide it. If something is wrong, release a new version.

After the first release, remove the note that the packages are not on nuget.org yet. It is in `README.md`, `README.de.md`,
`docs/en/getting-started.md` and `docs/de/getting-started.md`.

## When it does not work

| What you see | What to do |
| --- | --- |
| The tag must be another one | Delete the release and the tag. Make the release again with the tag from the message. |
| The pre-release mark does not fit | Delete the release and the tag. Make the release again with the right mark. |
| The run is green, but the step **Publish to NuGet** was skipped | Check the variable `PUBLISH_TO_NUGET`. Then open the run and choose **Re-run all jobs**. |
| No API key returned | Compare the policy on nuget.org with the table above, and check `NUGET_USER`. Then choose **Re-run all jobs**. |
| A test failed | Nothing was published. Delete the release and the tag, repair the code, and start again. |

If the upload stops halfway, choose **Re-run all jobs**. Packages that have arrived already are left out.

## The weekly job for rules

It is described in [Updating the rules](updating-rules.md#for-maintainers). GitHub switches off scheduled jobs in a
repository without any activity for 60 days. If that happens, open **Actions**, **Rule updates**, and switch it on again.
