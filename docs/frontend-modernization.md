# Frontend modernization

The inherited frontend modernization kept the DS4Windows runtime and WPF binding
layer intact while taking navigation, spacing, card and progressive-disclosure
inspiration from the [DS5 Bridge companion app](https://github.com/SundayMoments/DS5_Bridge).
Subsequent DS4Windows interface changes build on that foundation.

## Why the frontend remains WPF

DS4Windows has hundreds of mature WPF bindings and event handlers connected
directly to controller, profile, output-slot, automation, and diagnostic services. Replacing
that layer with Electron would require a second public API for nearly the entire program and
would make regressions easy to miss.

`BridgeShellStyles.xaml` provides the shared shell and component geometry, while
the existing view models remain the source of truth. Theme-specific colors stay in the
existing light and dark theme dictionaries, so runtime theme switching continues to work.

## Current navigation and feature coverage

The [user guide](user-guide.md) documents the live navigation and controls.
[Overview](user-guide.md#overview) hosts the controller summary, status and
customisable quick controls. [Settings](user-guide.md#settings) groups related
controls by purpose, with cross-section search and a remembered section.

The [Profile Editor](profile-editor.md) keeps the interactive controller
mapping canvas and gives detailed settings dedicated pages. The
[Advanced tabs](profile-editor.md#advanced) group output, feedback, audio,
input and connection options within the editor.

## Rules for the next UI passes

1. Backend settings remain authoritative; views do not maintain shadow copies.
2. A setting may move under **Advanced**, but it is not removed or silently reset.
3. Common pages use one title, one short description, flat content, and bordered cards.
4. Visible helper text is preferred to unexplained acronyms or tooltip-only documentation.
5. Device-specific controls remain visible only when their existing availability binding
   says the device supports them.
6. New features are isolated behind profile-backed services instead of being coupled to
   visual controls.

## Implemented feature services

Audio Haptics and Trigger Lab now have profile editor pages and dedicated
service/control implementations. Controller artwork also has project-owned
device-specific implementations. The original proposals for these features
must not be treated as outstanding roadmap tasks.

- `DS4Windows/DS4Control/AudioHapticsService.cs`
- `DS4Windows/DS4Forms/AudioHapticsControl.xaml`
- `DS4Windows/DS4Forms/TriggerLabControl.xaml`
- `DS4Windows/DS4Forms/ControllerArtwork.cs`

See the [user guide](user-guide.md) for the current profile navigation and
[roadmap](roadmap.md) for maintenance priorities.
