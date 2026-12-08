# Testing on your iPhone without a Mac or the paid Apple Developer Program

```
Windows: Unity exports the Xcode project
   -> GitHub Actions (free macOS machine): compiles an unsigned .ipa
   -> Windows: Sideloadly signs it with a free Apple ID and installs it over USB
```

Limits of a free Apple ID: the app stops opening after **7 days** (reinstall to renew), at most
**3** of your own apps on the phone, about **10 new app IDs per week**, no TestFlight or App
Store. ARKit works normally.

## One-time setup

### 1. GitHub repository
Create a **private** repository for this project and push it (the workflow file has to be on the
default branch before it can run). GitHub's free plan includes a monthly allowance of Actions
minutes for private repositories, with macOS minutes counted at a multiple; check your current
allowance under Settings > Billing. One build takes roughly 10-25 minutes.

From this folder, with the GitHub CLI signed in:

```powershell
gh repo create MyiOSGame --private --source . --push
```

### 2. Windows
- Install **Sideloadly** from its official site (sideloadly.io).
- Install the Apple components Sideloadly asks for (iTunes and iCloud, or Apple Devices). Its
  site lists which versions it supports.
- Use a **separate Apple ID** made for this. Sideloadly is a third-party app and needs the
  account's password to sign apps.

### 3. iPhone
- Connect it to the PC with a cable and tap **Trust** on the phone.
- After the first install: Settings > Privacy & Security > **Developer Mode** > on, then restart.
- Settings > General > **VPN & Device Management** > your Apple ID > **Trust**.

## Build

From the project folder (the Unity Editor can be open or closed):

```powershell
./tools/ios-cloud-build.ps1
```

It exports the Xcode project (menu **Ricoseu > Export Xcode Project (iOS)** does the same),
uploads it as a temporary GitHub prerelease, runs the macOS build, and downloads
`Builds/ipa/Ricoseu-unsigned.ipa`. Add `-Development` for a development build with Unity logs,
or `-SkipExport` to reuse the last export. It keeps the 2 newest temporary prereleases and
deletes older ones.

## Install on your iPhone

1. Open Sideloadly, plug in the iPhone.
2. Drag `Builds/ipa/Ricoseu-unsigned.ipa` into Sideloadly.
3. Enter the Apple ID from step 2 and press **Start**.
4. On the phone, trust the developer (step 3 above) the first time, then open the app.

Reinstall the same way when it expires after 7 days or when you have a new build.

## When it fails
- **Workflow build fails:** `gh run view <run id> --log-failed`, or the `xcodebuild-log`
  artifact on the run page.
- **"No GitHub repository found":** the folder has no GitHub remote; see step 1.
- **Export fails:** the project must compile. With no Editor open, the script prints the path of
  the batch-mode log.
