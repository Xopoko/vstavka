<p align="center">
  <img src="assets/Vstavka.png" width="80" alt="">
</p>

<h1 align="center">Vstavka</h1>

<p align="center">
  <strong>A free, open-source clipboard manager for macOS, Windows and Ubuntu.</strong><br>
  Find text, links and images you copied earlier. Your history stays on your device.
</p>

<p align="center">
  <a href="https://apps.apple.com/app/id6838294627"><img src="docs/images/mac-app-store.svg" width="172" height="44" alt="Download on the Mac App Store"></a>&nbsp;&nbsp;
  <a href="https://apps.microsoft.com/detail/9NVXW230R4PX"><img src="docs/images/microsoft-store.svg" height="44" alt="Get it from Microsoft Store"></a>&nbsp;&nbsp;
  <a href="https://snapcraft.io/vstavka"><img src="docs/images/snap-store.svg" height="44" alt="Get it from the Snap Store"></a>
</p>

<p align="center">
  <a href="#get-vstavka">Install</a> ·
  <a href="#keys">Shortcuts</a> ·
  <a href="#privacy">Privacy</a> ·
  <a href="#building-from-source">Build</a>
</p>

<p align="center">
  <strong>macOS demo · 24 seconds</strong> &nbsp; Find a photo by its source app, preview it and paste it into a journal.
</p>

https://github.com/user-attachments/assets/d34ed284-69e3-478f-ae2b-1581244ab801

Vstavka (Вставка) means “paste” in Russian. One shortcut opens a row of cards
at the bottom of your screen.

- **Search your history** of text, links, colors, images and file paths. Find a
  card by its contents or the app it came from.
- **Pin favorite clips** or group related snippets and prompts in collections.
- **Control what gets saved.** Pause history or exclude apps. Vstavka encrypts
  history on disk and has no accounts, cloud sync or analytics.

<details>
<summary>See the clipboard panel on a full desktop</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/desktop-dark.png">
  <img src="docs/images/desktop-light.png" alt="Vstavka along the bottom of a Mac desktop with cards for text, a link, a color, an image and a file">
</picture>

</details>

## Get Vstavka

| System | Install | Open the panel |
| --- | --- | --- |
| macOS 14+ · Apple silicon | [Mac App Store](https://apps.apple.com/app/id6838294627) | <kbd>⇧</kbd> <kbd>⌘</kbd> <kbd>V</kbd> |
| Windows 11 · x64 | [Microsoft Store](https://apps.microsoft.com/detail/9NVXW230R4PX) | <kbd>Ctrl</kbd> <kbd>Shift</kbd> <kbd>V</kbd> |
| Ubuntu 24.04+ · x64 | [Snap Store](https://snapcraft.io/vstavka) | <kbd>Ctrl</kbd> <kbd>Alt</kbd> <kbd>V</kbd> on X11 · [Set up GNOME Wayland](#snap-on-gnome-wayland) |

For an Intel Mac or macOS 13, [build the macOS app locally](#macos).
On Ubuntu, you can also [build for x64 or ARM64](#ubuntu).

### First run

The setup guide helps you choose a language, set a shortcut and try your first paste.

- **macOS** may ask for clipboard access. In the Mac App Store version, press
  **Return** to put a card back on the clipboard, then **⌘V** to paste.
  A local build can paste automatically with **Accessibility** permission.
- **Windows** asks you to select **Enable history** on a new Store installation.
  Press **Enter** on a card to paste into the previous window. If that window
  runs as administrator and blocks automatic paste, press **Ctrl+V** there.
- **Ubuntu** works directly on X11. On GNOME Wayland, follow the [Snap setup
  steps](#snap-on-gnome-wayland) or use the bundled helper in a [local build](#ubuntu).

<details>
<summary>First-run guide and permissions on macOS</summary>

![Choosing a language and setting the panel shortcut](docs/images/onboarding.gif)

<img src="docs/images/onboarding-permissions.png" width="560" alt="Clipboard access and optional automatic paste in a local macOS build">

</details>

### Snap on GNOME Wayland

The Snap needs **Vstavka Clipboard for Snap** on GNOME Wayland. The companion
extension supports GNOME 46 and 50.

1. [Download the extension ZIP](https://github.com/Xopoko/vstavka/releases/download/v1.3.0/vstavka-snap%40xopoko.github.io.zip).
2. In the download folder, run `gnome-extensions install --force vstavka-snap@xopoko.github.io.zip`.
3. Sign out and back in so GNOME loads the extension.
4. Enable **Vstavka Clipboard for Snap** in the Extensions app or run
   `gnome-extensions enable vstavka-snap@xopoko.github.io`.
5. Open Vstavka and choose a panel shortcut.

## Using Vstavka

### Find and preview clips

1. **Start typing** with the panel open. Each word can match the content, app
   name, item type or file path. In the demo, typing `Photos` finds the cards
   that list Photos as their source.
2. **Press ↓** to select a result, then **←** or **→** to browse. Press
   **Space** or click the eye to see a match in a long note or inspect an
   image at **100%**. Press **Space** again to return to the same card.
3. **Press Enter** or double-click to use the card. Vstavka restores it to
   the clipboard and pastes into the previous app when automatic paste is
   available. The next time you open the panel, it starts in **All** with
   an empty search.

Vstavka saves text without formatting. File cards keep paths, so the original
files must still be in place when you paste them.

### Keys

| Action | Windows and Ubuntu | macOS |
| --- | --- | --- |
| [Open or hide the panel](#get-vstavka) | **Ctrl+Shift+V** on Windows, **Ctrl+Alt+V** on Ubuntu X11 | **⇧⌘V** |
| Search the current category or collection | Type or **Ctrl+F** | Type or **⌘F** |
| Select the first result and move between cards | **↓** then **← / →** | **↓** then **← / →** |
| Toggle preview | **Space** | **Space** |
| Use the selected card | **Enter** | **Return** |
| Use plain text or copy file paths | **Shift+Enter** | **Shift+Return** |
| Use one of the first nine visible cards | **Ctrl+1** to **Ctrl+9** | **⌘1** to **⌘9** |
| Delete the selected card | **Delete** | **⌫** |
| Close preview, clear search, then hide the panel | **Esc** | **Esc** |

### Pins and collections

Right-click a card and choose **Pin** to keep it in **Pinned**. For a set of
snippets or prompts, click **+** beside the filters, name the collection and
choose a color. Right-click a card and choose **Add to collection**.

Collections keep items separate from everyday history. Right-click a collection
to rename it, change its color or delete it. **Deleting a collection also deletes
its contents.**

### Settings

Choose from 24 languages, switch themes, pick an accent color and decide
whether Vstavka opens at login. Windows also has separate copy and paste sounds.

If another app uses the panel shortcut, record a new one in **Settings**.
Include Ctrl, Alt or a system key such as Command or Super. On macOS, Alt is
Option. Ubuntu uses **Ctrl+Alt+V** by default so **Ctrl+Shift+V** stays
available for pasting in terminals.

<details>
<summary>Settings on macOS</summary>

<img src="docs/images/settings.png" width="520" alt="Appearance, shortcut, start at login, permissions and history settings">

</details>

## Privacy

- **Choose what to save.** Use **Pause saving** before copying sensitive
  information. Add apps to **Excluded apps** in Settings. Several password
  managers are excluded by default. Vstavka also respects
  [clipboard privacy markers](SECURITY.md#what-vstavka-protects).
- **Set a retention limit.** By default, Vstavka keeps up to 500 items from the
  last 30 days. Pinned items and items in collections stay until you remove them.
- **Delete one card or everything.** Press **Delete** on a card to remove it.
  **Clear history** in Settings also removes pinned items and collection contents.

If the system key store is unavailable, history stays in memory only until you quit.

<details>
<summary>Where Vstavka stores history and settings</summary>

| Platform | History and settings | Encryption |
| --- | --- | --- |
| Windows, Store app | `%LOCALAPPDATA%\Vstavka` | Windows Data Protection (DPAPI) for your account |
| Windows, local build | `%LOCALAPPDATA%\Vstavka.Preview` | Windows Data Protection (DPAPI) for your account |
| macOS | `~/Library/Application Support/Vstavka` for the local build, or `Library/Application Support/Vstavka` in the App Store sandbox | AES-256-GCM, key in your login Keychain |
| Ubuntu, local build | `$XDG_DATA_HOME/vstavka` (defaults to `~/.local/share/vstavka`) | AES-256-GCM, key in GNOME Keyring (Secret Service) |
| Ubuntu, Snap | `~/snap/vstavka/common/.local/share/vstavka` | AES-256-GCM, key protected by your desktop’s Secret portal |

</details>

Read the [privacy policy](https://github.com/Xopoko/vstavka-support/blob/main/PRIVACY.md)
or see [what encryption protects](SECURITY.md#what-vstavka-protects).

## Building from source

[![CI](https://github.com/Xopoko/vstavka/actions/workflows/ci.yml/badge.svg)](https://github.com/Xopoko/vstavka/actions/workflows/ci.yml)

Vstavka uses [Avalonia](https://avaloniaui.net/) on all three platforms.
Install Git and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
([10.0.400 or a later 10.0.4xx patch](global.json)), then clone and run the app.

```sh
git clone https://github.com/Xopoko/vstavka.git
cd vstavka
dotnet run --project src/Vstavka.Desktop
```

Add `-- --demo` to open it with sample items without reading your clipboard,
or `-- --demo --onboarding` to walk through the first-run guide.

### macOS

The local app supports macOS 13 or later. To build it on an Intel Mac, replace
`osx-arm64` with `osx-x64`.

```sh
dotnet publish src/Vstavka.Desktop -c Release -r osx-arm64 --self-contained -o artifacts/macos
scripts/package-macos-app.sh artifacts/macos artifacts
open artifacts/Vstavka.app
```

The bundle is signed ad hoc for local use, so macOS treats every rebuild as a
new app. After updating, turn Vstavka off and on again in **System Settings →
Privacy & Security → Accessibility**, and choose **Always Allow** when the
Keychain asks for the history key.

### Ubuntu

Publish to a permanent folder. For ARM64, replace `linux-x64` with `linux-arm64`.

```sh
dotnet publish src/Vstavka.Desktop -c Release -r linux-x64 --self-contained -o ~/.local/opt/vstavka
~/.local/opt/vstavka/Vstavka.Desktop
```

On GNOME Wayland, the first-run guide installs the bundled helper for GNOME
46–51 and authorizes this executable. Sign out and back in when prompted. If
you move the folder later, allow the new location in Settings → Permissions.
See the [GNOME helper instructions](gnome-extension/README.md) for manual setup.

### Windows

Exit the Store app first if it uses the same shortcut. The local build on
Windows 11 x64 keeps a separate history.

```powershell
dotnet publish src/Vstavka.Desktop -c Release -r win-x64 --self-contained -o artifacts/windows-preview
& ./artifacts/windows-preview/Vstavka.Desktop.exe
```

See the [MSIX instructions](packaging/README.md) to build for Microsoft Store.

### Tests

Each test suite is a console app. Run the core tests from the repository root.

```sh
dotnet run --project tests/Vstavka.Core.Tests
```

CI runs the suites on Windows, macOS and Ubuntu, and checks the GNOME helper in
a headless GNOME Shell session. The tests use synthetic data and never read
your clipboard. See [CONTRIBUTING.md](CONTRIBUTING.md) for the full list.

## Repository layout

<details>
<summary>Explore the source, platform adapters and packaging scripts</summary>

| Path | Contents |
| --- | --- |
| `src/Vstavka.Core` | History, search, pins, collections, encrypted storage and language catalogs |
| `src/Vstavka.Desktop` | Avalonia panel, first-run guide, settings and tray icon |
| `src/Vstavka.Platform*` | Clipboard, shortcut, paste and window adapters for Windows, macOS and Linux |
| `gnome-extension` | GNOME Shell helper for Wayland |
| `tests` | Test suites and performance probes |
| `scripts` | MSIX and macOS app bundle scripts |
| `packaging` | MSIX manifest template and package assets, see [packaging/README.md](packaging/README.md) |
| `store` | Store listing text, Microsoft Store and Mac screenshots, and archived Windows WPF screenshots |
| `docs` | [Cross-platform notes](docs/cross-platform.md), [localization notes](docs/localization.md) and the [manual acceptance checklist](docs/acceptance.md) |

</details>

## Support and contributing

Questions and bug reports go to
[vstavka-support](https://github.com/Xopoko/vstavka-support/issues/new/choose).
For code changes, see [CONTRIBUTING.md](CONTRIBUTING.md). Report security
issues privately as described in [SECURITY.md](SECURITY.md).

## License

The code is available under the [MIT License](LICENSE). The Vstavka name and
icon identify the official app. Please give forks their own name and icon.

The demo features “Cat Walk” by Arulo under the
[Mixkit Stock Music Free License](https://mixkit.co/license/modal/musicFree/).
