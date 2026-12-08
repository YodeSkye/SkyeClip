# SkyeClip
A lightweight, fast, and elegant clipboard manager for Windows.
![Tray Menu](media/SkyeClipTray.png)
![Viewer](media/SkyeClipClipViewer.png)
![Clip Explorer](media/SkyeClipExplorer.png)

---

## ⚡ Quick Overview
SkyeClip is a modern clipboard manager for Windows that captures everything you copy, 
keeps your history organized, and gives you fast access through a clean tray menu, 
Clip Explorer, and customizable HotKeys. SkyeClip includes Profiles
and a powerful Rules System that adapts to your workflow automatically.


---

## ✨ Features

### 📋 Clipboard History
- Automatically captures text, HTML, and rich-text content  
- Keeps a clean, searchable history  
- Smart duplicate detection prevents clutter  

### 📌 Pins
- Pin important clips to keep them safe and accessible
- Pinned clips are always available on top of the tray menu

### ⭐ Favorites
- Keep important clips for quick access  
- Favorites stay safe during purges  
- HotKey support for instant access  

### 🔔 Toast Notifications
- Optional visual feedback when new clips arrive  
- Clean & minimal 

### 🖼️ Clip Viewer
- View full content of any clip  
- Works from both History and Favorites  

### 🖼️ Scratch Pad
- Temporary space to store clips you’re working with, or even add clips together
- Edit the text directly in the Scratch Pad
- Cut, copy, and paste plain text between the Scratch Pad and other apps

### 🧩 Profiles
- Maintain completely separate clipboard environments (Work, Personal, DEV, etc.)
- Each profile has its own history, favorites, theme, and behavior settings
- Switch profiles instantly from the tray menu
- Move clips between profiles in Clip Explorer

### ⚡ Rules System
Automate SkyeClip based on your context:
- App Rules — trigger actions when specific apps are active
- Location Rules — react to your current network
- Time Rules — schedule behavior changes
- Content Rules — trigger actions based on clipboard content or formats
Rules can switch profiles, block capture, or perform other automated actions.

### 🔍 Clip Explorer
- Browse and search your entire clipboard history in a dedicated window
- Filter by type: Text, RTF, or HTML
- Filter using regular expressions (Regex)
- Sort by text, date, favorites, or last used date

### 📦 Import & Export
- Export clips to a zip file for backup or sharing
- Import clips from a file to restore or share between machines
- Import clips to the top of the tray menu

### 🧹 Auto‑Purge & Cleanup
- Automatically remove old clips after X days  
- Manual purge option for instant cleanup  
- Favorites are always preserved

### 🛠️ Database Optimization & Maintenance
- startup optimization to ensure database integrity
- Manual database vacuuming to reduce file size and improve performance

### ⚙️ Automatic Backups
- Regular backups of clipboard history
- Manual option
- Flexible schedule
- Auto‑purge of old backups
- Restore support

### ⚙️ Customizable Settings

### 🚀 HotKeys
SkyeClip supports customizable HotKeys for:

- Pinning / Unpinning the current clip
- Favorites / Unfavorite the current clip
- Opening the Viewer for the current clip
- Opening the Scratch Pad and pasting the current clip into it

(HotKeys can be configured in Settings.)

### 🛠️ Lightweight & Efficient
- Minimal CPU usage  
- Small SQLite database  
- No background services  
- Starts instantly and stays out of your way  

### 🤖 Smart Automation
SkyeClip can adapt to your workflow automatically:
- Switch to your Work profile when Outlook is active
- Block clipboard capture on public Wi‑Fi
- Switch to your DEV profile during work hours
- Trigger actions based on clipboard content
  
---

## 💡 Why SkyeClip?
Most clipboard managers are either too heavy, too limited, or too intrusive.
SkyeClip focuses on:
- Fidelity — preserves original clipboard formats
- Speed — instant capture and restore
- Simplicity — no clutter, no bloat
- Reliability — predictable behavior, clean UI
- Context‑aware — adapts automatically using Profiles and Rules

---

## 🖥️ System Requirements
- Windows 10 or later
- .NET 10.0 Runtime

---

## 📦 Installation
Download the latest release from the **Releases** page and run the installer.
The .NET Desktop Runtime is required for SkyeClip to run. If you don’t have it installed, you will be prompted to download it when first run.

Installer (Recommended): Download SkyeClipSetup.exe from the Releases page.
https://github.com/YodeSkye/SkyeClip/releases/latest/download/SkyeClipSetup.exe

Portable: Download SkyeClipPortable.zip, extract, and run SkyeClip.exe (requires the .NET Desktop Runtime).
https://github.com/YodeSkye/SkyeClip/releases/latest/download/SkyeClipPortable.zip

---

## 📦 Install via Scoop

Add the bucket and install SkyeClip (recommended for easy `scoop update skyeclip` updates):

```powershell
scoop bucket add yodesky [https://github.com/YodeSkye/scoop-bucket](https://github.com/YodeSkye/scoop-bucket)
scoop install skyeclip
```

Or install directly without adding the bucket:

```powershell
scoop install [https://raw.githubusercontent.com/YodeSkye/scoop-bucket/main/bucket/skyeclip.json](https://raw.githubusercontent.com/YodeSkye/scoop-bucket/main/bucket/skyeclip.json)
```
---

## 📝 What’s New (v1.4)

### New Features
- Import & Export
- Clip Pinning
- Plain Text Pasting
- Clip Merging
- Advanced Search Capabilities
- Database Optimization & Maintenance

### Improvements
- Various Improvements to Startup, data storage location, and UI

### Fixes
- Fixed critical exception bug

Full changelog available in app.

---

## 💾 Data Storage
SkyeClip stores your clipboard history locally using SQLite.  
No data is sent anywhere — everything stays on your machine.

---

## 📬 Issues
Found a bug or have a feature request?  
[Open an issue on GitHub](https://github.com/YodeSkye/SkyeClip/issues).

---

## ❤️ Support the Project
If you enjoy SkyeClip and want to support development, consider sponsoring or donating via GitHub Sponsors or PayPal. Links available in the About window.

---

## 📄 License
GPL-3.0 License

---

# Using from the repo:

### Requirements
- Visual Studio 2022 or 2026
- .NET 10 SDK

## 📥 Installing SkyeLibrary from a Local `.nupkg` File

SkyeClip depends on SkyeLibrary, which is included in the release. But you can also download it from my SkyeLibrary repository to install into your development environment.
To install it in Visual Studio(After cloning this repo):

1. Open **Visual Studio**
2. Go to **Tools > NuGet Package Manager > Package Manager Console**
3. Run the following command, replacing the path with wherever you saved the `.nupkg` file:

    ```powershell
    Install-Package SkyeLibrary -Source "C:\Path\To\Your\Package"
    ```

    > 💡 Example: If you saved the `.nupkg` to `Downloads`, use:
    > ```powershell
    > Install-Package SkyeLibrary -Source "C:\Users\YourName\Downloads"
    > ```

Make sure the **Default Project** dropdown (top of the console) is set to the project you want to install into.
