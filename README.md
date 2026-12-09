# Logitech BatteryCheck

**A lightweight Windows utility for checking the battery level of your Logitech wireless mouse.**

[![Platform](https://img.shields.io/badge/platform-Windows-blue?logo=windows)](https://www.microsoft.com/windows)
[![Language](https://img.shields.io/badge/language-C%23-68217A?logo=csharp)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![License: GPL v2](https://img.shields.io/badge/License-GPL%20v2-blue.svg)](https://www.gnu.org/licenses/old-licenses/gpl-2.0.en.html)
[![Version](https://img.shields.io/badge/version-1.0.0-blue)](https://github.com/aymoon4/BatteryCheck/releases)

---

## Overview

**Logitech BatteryCheck** is a small, lightweight Windows application that allows you to check the battery level of your Logitech wireless mouse directly from your desktop.

No additional software suite or unnecessary background services are required. Simply launch the application to view the battery information reported by your connected mouse.

<img width="414" height="266" alt="screenshot-2" src="https://github.com/user-attachments/assets/cd2213b4-d81b-43e5-a79e-242f3b44b4b9" />
<img width="413" height="272" alt="screenshot" src="https://github.com/user-attachments/assets/6f9f20e6-7e3c-4ea2-beeb-3cf805389392" />

## Features

- **Battery Monitoring** – View the current battery percentage of your connected Logitech wireless mouse.
- **Automatic Battery Checks** – Configure battery monitoring to check the battery level at intervals of up to 10 minutes.
- **Windows Startup** – Optionally launch BatteryCheck automatically when Windows starts.
- **System Tray Integration** – Minimize the application to the Windows system tray and keep it running in the background.
- **Tray Battery Indicator** – Display the current battery percentage directly in the system tray for quick access.
- **Low Battery Notifications** – Receive a warning notification when your mouse battery reaches 15%.
- **Battery Logging** – Keep logs of battery information to track battery levels over time.
- **Lightweight** – Designed to be simple and resource-friendly.
- **Standalone Application** – Run the executable without installing additional software.
- **Easy to Build** – Compile the application yourself using the included build script.
- **Privacy Friendly** – No accounts, cloud services, or unnecessary data collection.

## Supported Devices

The application is designed with the **Logitech G305 LIGHTSPEED Wireless Gaming Mouse** in mind.

Device compatibility depends on whether Windows exposes the relevant battery information through the supported hardware interface.

Other Logitech wireless devices may or may not work.

> **Note:** Compatibility has not been independently verified for every Logitech device. Results may vary depending on the mouse, receiver, drivers, and Windows version.

---

# Getting Started

There are two ways to use Logitech BatteryCheck.

- **Option A:** Download and run the prebuilt executable.
- **Option B:** Build the executable yourself from source.

## Option A – Download and Run

The easiest way to get started is to download the precompiled application.

### 1. Download

Go to the [Releases](https://github.com/aymoon4/Logitech-Wireless-Battery-Checker/releases) page and download:

`BatteryCheck.exe`

### 2. Verify Your Download

Before running the executable, verify that the downloaded file matches the officially published release.

**Expected SHA-256 hash:**

```text
6E5C41C2114FBC7F052F2AF5EE073C4965904A72D12F96A6E604C680B0EE570A
```

Open PowerShell in the folder containing the downloaded executable and run:

```powershell
Get-FileHash .\BatteryCheck.exe -Algorithm SHA256
```

Alternatively, use Windows Command Prompt:

```cmd
certutil -hashfile BatteryCheck.exe SHA256
```

You can also compare the hash automatically in PowerShell:

```powershell
(Get-FileHash .\BatteryCheck.exe -Algorithm SHA256).Hash -eq "6E5C41C2114FBC7F052F2AF5EE073C4965904A72D12F96A6E604C680B0EE570A"
```

The result should be:

```text
True
```

> **Security warning:** Do not run the executable if its SHA-256 hash does not match the published value. A matching hash confirms that the file matches the published release, but does not independently guarantee that the software is safe.

### 3. Run the Application

Once verified:

1. Double-click `BatteryCheck.exe`.
2. Make sure your Logitech wireless mouse is connected.
3. The application will attempt to retrieve the battery information.
4. View the reported battery level in the application window.

No installation is required.

---

## Option B – Build from Source

If you prefer to compile the application yourself, you can build it directly from the source code.

### Requirements

- Windows 10 or Windows 11.
- Git (optional, for cloning the repository).
- .NET SDK compatible with the project's source code and build configuration.
- Windows Command Prompt or PowerShell.

### 1. Clone the Repository

```bash
git clone https://github.com/aymoon4/BatteryCheck.git
```

Navigate into the project directory:

```bash
cd BatteryCheck
```

### 2. Build the Application

Run the included build script:

```cmd
BuildExe.bat
```

The script will compile the C# source code and generate the executable.

### 3. Run the Executable

After the build completes, locate the generated `BatteryCheck.exe` and launch it.

> **Note:** A locally compiled executable will normally have a different SHA-256 hash than the official release. This is expected. The published hash only applies to the exact executable distributed through the official GitHub release.

---

# Usage

Using Logitech BatteryCheck is straightforward.

1. Connect your Logitech wireless mouse to your computer.
2. Launch `BatteryCheck.exe`.
3. Allow the application to retrieve the available battery information.
4. Check the battery percentage displayed in the application.

The application relies on battery information made available by Windows and the connected hardware.

If no battery information is available, make sure your mouse is connected and that Windows can communicate with its wireless receiver.

---

# How It Works

Logitech BatteryCheck is written in C# and uses Windows hardware interfaces to retrieve battery information exposed by compatible Logitech devices.

The application:

1. Communicates with the relevant Windows hardware interface.
2. Retrieves the available battery information.
3. Processes the returned information.
4. Displays the battery level in a simple desktop interface.

The application does not require a Logitech account or cloud connection to perform its intended function.

---

# Privacy

Logitech BatteryCheck is designed to operate locally on your Windows computer.

- No user accounts.
- No cloud synchronization.
- No telemetry or analytics.
- No intentional collection or transmission of personal data.

The application only accesses the hardware information required for its functionality.

---

# Troubleshooting

### The application does not detect my mouse

- Make sure your Logitech mouse is switched on.
- Check that the wireless receiver is connected.
- Try reconnecting the receiver.
- Verify that your mouse is compatible with the application.

### No battery percentage is displayed

Windows may not expose battery information for your particular device or receiver.

Try reconnecting the device or checking whether the battery information is available through Windows.

### Windows displays a security warning

Windows may display a warning for unsigned applications downloaded from the internet.

Only run the executable if you trust its source and have verified its SHA-256 hash against the official release.

### The build script fails

- Verify that the required .NET SDK is installed.
- Make sure you are running the build script on Windows.
- Check that the source files are present.
- Review any error messages printed by the build script.

---

# Project Structure

```text
BatteryCheck/
│
├── BatteryCheck.cs       # Main application source code
├── BatteryCheck.exe      # Windows executable
├── BatteryCheck.ico      # Application icon
├── BuildExe.bat          # Build script
├── LICENSE               # MIT License
├── README.md             # Project documentation


```

---

# Uninstalling

Logitech BatteryCheck does not require a traditional installation.

To remove it:


1. Close the application.
2. Delete `BatteryCheck.exe`.
3. Delete the project folder if you cloned or built the source code.

No uninstaller is necessary.

---

# License

This project is licensed under the **GPL-2.0 license**.

See the [LICENSE](LICENSE) file for more information.

---

**Logitech BatteryCheck** – Simple battery monitoring for your Logitech wireless mouse.

[View Releases](https://github.com/aymoon4/Logitech-Wireless-Battery-Checker/releases) · [Report an Issue](https://github.com/aymoon4/Logitech-Wireless-Battery-Checker/issues)
