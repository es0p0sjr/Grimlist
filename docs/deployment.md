# Deployment

GrimList ships as two files that users install themselves: a Windows MSI and an Android APK. There is no server, app store release or automatic update. Setup is in [development.md](development.md); general checks are in [testing.md](testing.md).

TODO: confirm by running. Commands here were checked against the scripts, not executed, when this page was written.

## Before you start

- Packaging is not permission to upload, publish or contact testers. Leave local files for review unless the user asks for distribution.
- Do not refresh rules or points as part of a packaging task.
- Never include a units package or other 40kdc-data unit data. See [open data risks](data-and-storage.md#open-data-risks).
- Run Release builds one at a time; they share build intermediates.
- Build in the existing source tree. Do not copy the repository per task or version.

## What ships

| | Windows | Android |
| --- | --- | --- |
| File | `GrimList-<version>-win-x64.msi` | `GrimList-Android-<version>.apk` |
| Runs on | Windows 10/11 x64 | Android 11 (API 30) or later, ARM64 and x64 |
| Runtime | Private .NET Desktop runtime in the package | Embedded |
| Identity | Stable MSI upgrade code | `com.grimlist.mobile` |
| Signing | Unsigned | Android debug certificate |
| Program files | `%LOCALAPPDATA%\Programs\GrimList` | Managed by Android |
| User data | `%LOCALAPPDATA%\GrimList` | App-private storage |

The installers never contain or remove user data. State the unsigned MSI and debug-signed APK plainly in release notes.

## Version

Raise all of these for every community release:

| File | Value |
| --- | --- |
| `Directory.Build.props` | `<Version>` |
| `src/GrimList.Mobile/GrimList.Mobile.csproj` | `<Version>` (same value) |
| `src/GrimList.Mobile/GrimList.Mobile.csproj` | `<ApplicationVersion>` (next integer) |

Current source: version 0.2.43, Android code 44. Never ship changed binaries under a version that was already delivered.

## Packaged catalogue

Do this only when the release is meant to change library data.

1. Export the accepted library with the data CLI's `export-library` command. See [interfaces.md](interfaces.md#data-cli).
2. Build the resource, using the next installation revision:

   ```powershell
   python scripts/Build-IncludedLibrary.py <library.json> --release <release-id> --install-revision <next-integer> --output src/GrimList.Application/Resources/packaged
   ```

3. Validate it with `scripts/Test-BundledEnhancements.ps1`. The validator in `tools/GrimList.Bootstrap/Program.cs` expects the current points package and exactly 2,910 active stratagems, so a deliberate data change means updating that check too.

Both apps install the catalogue once per revision, in one transaction, and keep armies and earlier snapshots. If the revision is not raised, existing users never receive the new catalogue. Never use a database from a user or developer as the source file.

`--output` defaults to `Resources/included`, so always pass it.

## Build

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Publish-StandaloneAndroid.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Publish-StandaloneWindows.ps1 -UseInstalledRuntime
python scripts/Build-WindowsInstaller.py
```

| Step | Output |
| --- | --- |
| Android | `artifacts/builds/android/<version>/` with the APK and its `.sha256` |
| Windows payload | `artifacts/builds/windows/<version>/` |
| Windows installer | `artifacts/installers/windows/<version>/` |

- Both publish scripts first validate the bundled catalogues.
- `-UseInstalledRuntime` copies the runtime from `C:\Program Files\dotnet`. Use `-RuntimeVersion` (default 10.0.10) and `-DotNetRoot` to change it. Without the switch, the build needs .NET runtime packs from NuGet.
- For Android, override `-JavaSdkDirectory` and `-AndroidSdkDirectory` if your paths differ from the script defaults.
- The MSI builder needs Python 3.12 for `msilib`.

### Test identities

| Build | Command | Package |
| --- | --- | --- |
| Isolated Android test | `scripts/Publish-StandaloneAndroidTest.ps1` | `com.grimlist.standalonetest` |
| Android performance | `scripts/Publish-StandaloneAndroid.ps1 -PerformanceChecks` | `com.grimlist.perftest` |
| MSI lifecycle test | `python scripts/Build-WindowsInstaller.py --test-identity` | Separate product and upgrade codes |

Never distribute these.

### Automatic cleanup

After a package passes its checks, the build calls `scripts/Complete-Build.ps1`. It deletes **older numbered versions of the same package type** under `artifacts/`. It never touches `.local` or the root delivery folders. A failed build keeps the previous package. Copy an old package elsewhere first if you need to keep it.

## Verify

Test the exact files you will deliver.

```powershell
# Android
python scripts/check_android_startup.py <apk>
python scripts/Verify-AndroidRelease.py --apk <apk> --version <version> --code <code> --certificate <sha256> --evidence <directory>

# Windows
python scripts/Test-WindowsInstaller.py --msi <msi> --evidence <directory> --run-app-acceptance
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-WindowsInstallerUi.ps1 -Installer <msi> -EvidenceDirectory <directory>
```

- `Verify-AndroidRelease.py` reads `ANDROID_HOME`, with a machine-specific default, and has a hard-coded JDK 21 path. Add `--serial <device>` to include a device.
- Take the certificate value from the previous release note. It must not change, or updates over an existing install will fail.
- On a phone, update in place with `adb install -r`, then cold launch and check the version. Never uninstall the user's app or clear its storage.
- `Test-StandaloneAndroid.py --clear-data` erases app data. Use it only on a disposable emulator.
- `Test-WindowsInstallerUi.ps1` opens the installer and cancels it. It needs a machine where GrimList is not installed.

Known gap: package checks do not cover a full MSI install, repair, upgrade and uninstall. TODO: confirm whether that has been tested on a normal user account.

## Deliver

1. Copy the verified MSI and APK to a root folder named after the version, with `INSTALL.txt` and `SHA256SUMS.txt`.
2. Write `docs/distribution/release-<version>.txt` with changes, sizes, hashes, checks that ran and known gaps.
3. Update the version in [README.md](../README.md).

The latest note is [release-0.2.43.txt](distribution/release-0.2.43.txt). TODO: confirm whether any installer has been uploaded to GitHub Releases; the README says the first upload is pending.

## Publish data for Sync data

The [`sync/`](../sync/README.md) folder on the `main` branch is what **Sync data** downloads, so a push to `main` that changes it is the publication. There is no server or release to maintain. Installers are not needed for new data. Only the project owner decides to publish.

| File | Take over new content |
| --- | --- |
| `sync/grimlist-data-11e.json` | `python scripts/update_sync_data.py package <package.json>` |
| `sync/wahapedia-stratagems-11e.zip` | `python scripts/update_sync_data.py stratagems` downloads the current export from Wahapedia; `--from <zip>` uses one that you have |

1. Build the data package in `GrimList.DataLibrary` and check it there with `grimdata`.
2. Run the command above. It refuses a damaged or older file, other content under a used revision, and 40kdc-data unit data. It never commits or pushes.
3. Run `python -B scripts/update_sync_data.py check` and the harness with `--library-sync-only`, which reads the files in `sync/` with the app's own code.
4. Commit only `sync/`, and push to `main`. The apps can still get the previous file for about five minutes.
5. Press **Sync data** in an app with a test library.

To withdraw a bad package, publish a corrected one with a higher revision. Apps ignore an older revision, so putting the previous file back does not undo an update that a user already applied.

Limits:

- An app refuses a whole package that has an errata operation it does not know. Release the app that knows the operation first, then publish.
- The app refuses a published file that has the revision of its included copy but other content. New content always needs a higher revision.
- Versions up to 0.2.43 do not read `sync/`. They look for `mfm-points.json` (format 1) on the GitHub release tag `data-points`, which did not exist on 2026-12-29. The current Windows build reads that file only under **Advanced**.
- Do not rename the repository, the `main` branch or the folder: installed apps have the address built in.
- No phone was measured. With the errata, on 2026-12-30, **Apply** took 65 seconds on an emulator with 4 GB, and 43 seconds with a peak of 3.1 GB on Windows. With 2 GB, Android stopped the app on the emulator during **Apply**.

## Update an installed app

- **Windows:** close GrimList, then run the new MSI over the old version.
- **Android:** install the new APK over the existing app.

On first launch, a new packaged catalogue activates and armies stay. Selections that no longer exist are kept and flagged for review.

## Runtime configuration

There is no settings file. `--data-dir` selects the data directory on Windows, and `GRIMLIST_PDFTOTEXT` can point to the PDF extractor. Everything else is stored in the database.

## Support

- **Logs:** there is no telemetry or central log. Users can create a local bug report ZIP and choose where to send it.
- **Backup:** copy the data directory while the app is closed. See [data-and-storage.md](data-and-storage.md#backups-and-recovery).
- **Rollback:** the MSI refuses to install over a newer version and asks the user to uninstall first; armies are kept. TODO: confirm that an older app can open a database written by a newer one. Back up the data directory before trying.

More background: [windows-installer.md](distribution/windows-installer.md) and [standalone-installation.md](distribution/standalone-installation.md). Both are partly historical.
