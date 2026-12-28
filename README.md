# Phonon SAPI

Offline Phonon voices for Windows applications that use Microsoft SAPI 5.
Includes 107 voices in English, French, German, Spanish and Portuguese, including
English character voices. The model and voices are included, with no speech
server or first-use download required.

## App support and voice requests

Think of this app as the shopkeeper and Gradium as the maker. We make
Gradium's voices available on this platform and help when they don't work
here. Gradium makes the speech models and decides what to add to them.

- Report problems with installation, downloads, accessibility, voice imports,
  or playback in [this app's GitHub issues](https://github.com/OnjLouis/phononSAPI/issues).
- Request new voices, languages, or expressive and emotional speaking styles
  through [Gradium's Phonon feedback form](https://gradium.ai/feedback?product=on-device-tts&type=improvement).

## Changelog

### 2.0.17

Full slash dates now use local month names or the usual spoken date form in all 15 languages. For ambiguous dates, US English reads month first and UK English reads day first. Polish scores and ratios use clearer number endings.

Short calendar dates such as Mon 28 Dec are expanded in context. Portuguese voices read plain hundreds and thousands more reliably.

### 2.0.16

German voices read take numbers and recording filenames more reliably. Common fractions before units, ratios and scores have clearer readings in more languages. Korean and Japanese voices no longer treat the hyphen in supported recording labels as a minus sign. Swedish technical names and sentence breaks around abbreviations and decimals have also improved.

### 2.0.15

- French voices now spell out list positions such as 11 sur 33 to help prevent skipped or repeated numbers.

### 2.0.14

- Improved Arabic letter names and vowel marks, and French numbers, dates and abbreviations.

- App language changes the settings window, voice and language managers and quick Help independently of the speech voice. System default follows Windows. The full manual is in English.
- All ten downloadable languages now read emoji names, including flags and joined emoji.

- Treble gain adjusts high frequencies for all voices and imported voice previews.
  Choose 0 dB (unchanged), +3 dB or +6 dB. Changes apply to the next speech request.

### 2.0.13

- English voices distinguish scores from times, read fractions in context and
  expand compact durations such as `1m 39s`.
- Clearer dates, battery and energy units, chapter numbers and long identifiers.
  A bare slash pair can still be a date. Hyphens in addresses and options are preserved.

### 2.0.12

- A native ARM64 edition uses the ARM CPU for speech even in emulated x64
  and 32-bit SAPI applications. Status shows the engine that actually runs.
  The x64 and ARM64 editions receive their own updates.
- Open compatible voice files from File Explorer. Phonon does not change
  the default file association or the default Windows voice.
- Retry GPU from Settings after a fallback, without restarting speech apps.
  The Settings window also fits smaller screens and enlarged text better.
- Choose a reading fallback voice for another language. UK English uses
  "and" in larger numbers and retains pounds and pence. Gradium's rules
  improve reading dates, fractions, comparisons and units.
- Arabic spelling and standalone character speech name hamza on the line.

### 2.0.9

- **Reading fallback** lets Phonon use a second voice for another language.
  It is off by default and does not change the system voice.
- UK English uses "and" in numbers such as 356 and 2026 in sentences.
  US English keeps its own number style.

### 2.0.8

Clearer English numbers and 24-hour times. UK English voices say "one
hundred and five"; US English voices keep "one hundred five". Also improves
selected English pronunciations and Arabic character echo.

### 2.0.7

- Added optional Volume boost to Phonon SAPI settings. It makes speech louder
  in SAPI apps, respects mute and is off by default.

### 2.0.6

- Arabic spelling and isolated-character speech now name hamza above alif.
  Ordinary Arabic words are unchanged.

### 2.0.5

- Fixed Voice Manager opening with all 107 built-in voices.
- If a speech application is holding Phonon open, the Windows Installer
  offers Retry and keeps the same installation open while you close the app.

### 2.0.4

- Improved pronunciation of letters and digits in SAPI spelling requests.
- English speech reads standalone Ctrl as Control.

### 2.0.3

- Five new built-in English voices: Reuben and Tilly (UK), and Sterling,
  Marlowe and Brooklyn (US). No model download is needed.

### 2.0.2

- Import or preview a voice with an installed language pack. Removing the pack
  retains the import and its language assignment. Reinstall the pack or assign
  another language in Manage Imported Voices.

### 2.0.1

- Downloaded voices use their own language models in SAPI instead of
  incorrectly speaking with an English voice.
- Downloaded voices show their Phonon name and language in Windows voice lists,
  just like the built-in voices.
- Windows Installer keeps a local copy of the matching package for offline repairs.

### 2.0.0

- Ten downloadable languages add 58 voices, available in both 32-bit and
  64-bit speech applications. The original five languages remain bundled.
- Manage Language Packs supports batch download and removal, Select all,
  and completion notices. Installed languages appear first, and Status lists them.
- Previous and Next announce their destination and wrap in both preview pickers.
- Closing settings during a download asks whether to cancel and close or keep downloading.

### 1.0.14

- Try **Smooth Say All** in Phonon SAPI settings to shorten some gaps between individually bookmarked words. It is off by default. It preserves bookmarks and explicit pauses, but may not eliminate word-by-word reading in every application.

### 1.0.13

- Reduced excess pauses when an application such as JAWS puts bookmarks between individual words. Bookmarks and explicit pauses are preserved.

### 1.0.12

- Manual installation uses a standard setup wizard with an optional desktop shortcut.
- Checking for updates with Shift+F1 installs an available signed update without a second confirmation. Windows permission and app-in-use prompts still apply.
- If an app starts using Phonon during installation, use Retry without downloading the installer again.
- Diagnostics can record how an application splits SAPI requests, without recording spoken text.

### 1.0.11

- Choose a graphics adapter instead of Automatic. Status identifies the adapter in use.
- Improved GPU initialization on drivers that offer more than one compatible memory type.
- Use Voice variation to try less or more expression while leaving the default unchanged.

### 1.0.10

- Preview a voice before importing it. Correct an imported voice's language without replacing it.
- Status reports built-in and imported voice counts as well as the current speech backend.

### 1.0.9

- English speech reads UK currency in pounds and pence, including "one penny."

### 1.0.8

- Choose shorter or longer pauses in Phonon speech from the settings app.
- Enable **Play when voice changes** to hear the preview while selecting a voice.
- Press **Ctrl+T** to play and **Ctrl+R** to reset the sample without leaving the current control.
- Setup asks before installing and helps you deal with apps that are using Phonon.

### 1.0.5

- The fastest settings in SAPI applications now speak faster. The default
  speed, slower rates and lower speed increases are unchanged.

### 1.0.4

- Check for updates with Shift+F1. The shortcut is announced separately from the button name.
- The updater lists the apps using Phonon. When Windows can safely reopen them, it can close and reopen them for you. Otherwise, you can queue the update for your next restart.

### 1.0.3

- Import compatible Phonon voice files and use them in 32-bit and 64-bit SAPI applications.
- Preview samples follow the selected language without replacing your own text.

### 1.0.1

- Improved speech-generation efficiency on CPU and GPU without changing the model or voice data.
- Kept frequently used voices ready while browsing larger voice selections, avoiding unnecessary delays when returning to them.

### 1.0.0

First release, with multilingual voices, GPU acceleration, rate, pitch and volume
controls, fast voice switching, a settings application, diagnostics and signed
updates. Supports both 32-bit and 64-bit SAPI applications.

## Installation

Requires 64-bit Windows 10 or later, .NET Framework 4.8 and an AVX2-capable
processor. Both 32-bit and 64-bit SAPI applications can use the voices. A compatible installed Vulkan
graphics driver is recommended; CPU operation is available but may be slower.
No CUDA toolkit or graphics-driver installer is included.

Open the downloaded **Phonon SAPI Setup** and follow the Windows Installer wizard.
On the feature selection screen, enable **Desktop shortcut** if you want one.
You can cancel before installing. Windows may request administrator approval.
If apps are using Phonon, Setup names them and lets you retry with the same
download. When all listed apps support safe reopening, you can let Windows close
and reopen them. Keep your screen reader running. Switch it to another voice
if it is listed, or choose **Install at next restart** for an upgrade.
Setup installs the application, registers the voices and adds a Start menu
shortcut. Your default Windows voice is not changed. Reopen
your reading application, then choose a voice such as **Elodie-Rose - Phonon
(English UK)**.
For unattended deployment, run Setup with `--quiet` from an already elevated
command prompt. It does not close apps or restart Windows. The command returns
a nonzero exit code if the install needs attention.

The settings application groups voices by language, then alphabetically. SAPI
and other applications may order them differently.

Open **Phonon SAPI** from the Start menu to preview voices, choose GPU acceleration,
read this manual or check for updates. Language filters the application's list;
it does not translate text. Other SAPI applications list the voices individually.
**Check for updates** (Shift+F1) installs a verified update in the background
once Windows grants administrator approval. If another app is using Phonon,
you can choose how to proceed. Scheduled checks still ask before installing.
The preview sample follows the selected voice's language. Your own text stays
in the box when you switch voices. **Reset Sample** restores the example for the
selected voice.

## Downloadable languages

Use **Manage Language Packs** to see download sizes. Installed packs appear
first when the list opens. Use **Select all** or Control+A to select every
pack, or select the specific packs you want, then choose **Download** or
**Remove**. Close the dialog to continue the download while settings stays open.
Phonon shares these
downloads with its screen-reader add-on on the same Windows account, so
removing a pack removes it from both editions. If an application still lists
a removed voice, reopen its voice picker or restart the application; the
removed voice will use a built-in fallback in the meantime.

Optional packs: Arabic, Dutch, Finnish, Hindi, Italian, Japanese, Korean,
Norwegian Bokmal, Polish and Swedish. They work offline after download.

## Imported voices

Use File Explorer's **Open with > Phonon SAPI** on a compatible `.safetensors`
file to open the same preview and import dialog with the name filled in. It
adds the voice to the Windows SAPI catalogue only after you confirm. The
native Phonon add-on for NVDA has a separate voice library.

In **Manage Imported Voices**, use
**Add Voice** to choose a compatible `.safetensors` file. Use **Preview Voice**
to hear it before saving. Preview uses English until you choose a language.
Give it a name and select its spoken language. If the language is wrong, select
the import and choose **Change Language**; it remains the same voice in your
speech applications. Phonon keeps a copy for your Windows account and leaves
the original file alone. Select the import and use **Remove Voice** to
remove that copy. Reopen other speech applications if their voice list has not
refreshed. If an application still holds a removed voice open, Phonon uses a
built-in voice until you select another one.
The speaking rate and volume are normally controlled by the reading application;
pitch is supported through SAPI XML. Audio uses that application's selected
SAPI output device or file, not a separate Phonon playback device.
In the settings application, rate and pitch range from 0 to 100; 50 is neutral.
Other SAPI applications retain their own control ranges.
**Volume boost** is off by default. Enable it for up to about 3.5 dB more
speech volume, with a soft limiter to prevent clipping. It applies from the
next utterance in any application using Phonon SAPI and respects mute.

This is a SAPI 5 engine, not a OneCore voice package. Applications that only use
Windows OneCore voices are not supported. Windows on ARM and non-AVX2 processors
have not been verified.

## Speech Behaviour

The model generates human-like speech. Single letters, abbreviations and numbers
can be less reliable than longer phrases. Pause and resume are handled by the
SAPI application; Stop or Purge cancels generation and discards pending output.
The model stays ready for faster voice changes while your reading application
is using it. No background speech service starts at sign-in.

GPU acceleration is on by default. If GPU initialization fails, the host quietly
uses CPU synthesis. **Graphics adapter** defaults to **Automatic**. Choose an
adapter if Windows has more than one or if Automatic picks the wrong one.
Changes take effect on the next utterance.
**Voice variation** is experimental. **Default** preserves the original speech.
**Less** and **More** change how much the model can vary its phrasing and
intonation. The setting applies to all voices; the difference can be subtle.
**Pause length** keeps the original timing with **Default** or adjusts longer
gaps within speech with **Shorter** or **Longer**. It applies to the next
utterance in any application using a Phonon SAPI voice.
**Status** reports built-in and imported voice counts and the engine actually
running. Vulkan shows the graphics adapter when known. CPU Status distinguishes
native x64, native ARM64, and x64 emulation on ARM where Windows can identify
the speech process. The architecture of the app using a voice does not decide
which engine runs it.
The Windows ARM64 package uses native CPU synthesis for both native and
emulated SAPI applications. GPU acceleration is not available in that package.
When Status says GPU initialization was unavailable, choose **Retry GPU**. Each affected app retries
on its next speech request without restarting the app. If the retry fails or
does not start in time, the app continues using its existing CPU engine.
Before speech has initialized an engine, it reports that no result is available.
Different applications can hold independent engines and therefore use additional
memory. Text, audio and voice data are not uploaded.

Use **Adjust reading fallback** to choose one installed language and voice.
Phonon uses it for matching language tags or a distinct script, such as
Arabic mixed into English. It does not guess between untagged languages that
share a script. The primary and alternate can both stay ready after use.
Choose **None** to turn this off. If the alternate is unavailable, Phonon
keeps using the primary voice.

Bookmarks and explicit XML pauses are supported. Precise word highlighting,
phoneme/viseme events, SAPI pronunciation lexicons and sentence-skipping are not
supported. Skip requests report zero skipped sentences.

## Updates And Removal

Update checking can be Never, Hourly or Daily. Daily is the default. Checks occur
when the Phonon SAPI application is opened and while it remains open; there is no
always-running updater. **Check for updates** or **Shift+F1** checks immediately. Update checks
and approved downloads contact GitHub; synthesis itself is entirely offline.

Updates require a valid signature and matching product, version, size and hash.
If another application is using Phonon, the settings window stays open and
lists the applications using it. Keep your screen reader running, but switch
it to another voice if it is listed. Save your work, close the other listed applications and choose
**Retry**, or choose **Cancel**. If all the listed apps support Windows' app
restart feature, **Close apps and update** can close and reopen them for you.
Save your work first. The updater does not automatically close screen readers.
If you cannot safely close an app, choose
**Install at next restart**. After you approve the administrator prompt, the
verified update is queued. Save your work and restart Windows when ready;
Phonon does not restart it or close any apps for you. Open Phonon SAPI again
after signing in to see the result. To cancel before restarting, check for
updates again and confirm that you want to cancel the scheduled update.
Once Windows Installer starts, the settings window closes. Reopen Phonon SAPI
from the Start menu afterward. Windows Installer checks again for applications
using Phonon and does not force a restart.

Updates replace the existing application in one folder rather than retaining
copies of previous versions. Failed upgrades roll back. Saved preferences and
the default voice are preserved. Successful updates remove their temporary
downloaded installer.
Abandoned downloads older than 24 hours are cleared the next time the settings
application opens.

**Repair installation** uses Windows Installer to restore application files.
It may ask for the original installer; download the matching version again if
you no longer have it. **Remove application**, or Uninstall in Windows' installed
apps list, removes the application and its voice registrations while preserving
your saved preferences. Other speech engines are not removed.

The application records bounded diagnostics under Local AppData in the
PhononSAPI folder; it does not record spoken text or audio.
**Diagnostics** displays the recent application and host logs without opening
Explorer. **Refresh** updates them on demand; **Copy** copies the displayed
text. The view does not refresh automatically while you read it.

For a speech request problem, choose **Start SAPI trace** in **Diagnostics**,
then reproduce the problem. The trace stops after two minutes, or you can
choose **Stop SAPI trace** sooner. Choose **Refresh** to see the trace.
Each `Speak` line is one call, with fragment action codes and character
counts. A new trace replaces the previous one. It does not record spoken
text, audio, or bookmarks' text.

## Downloads And Support

- [Download Phonon SAPI](https://github.com/OnjLouis/phononSAPI/releases/latest)
- [Project, source code and issue tracker](https://github.com/OnjLouis/phononSAPI)
- [Phonon for NVDA](https://github.com/OnjLouis/phononNVDA)
- [Phonon for Mac (Apple Silicon)](https://github.com/OnjLouis/phononMac/releases/latest)
- [Andre Louis software catalogue](https://onj.me/software)
- [Contact Andre Louis](https://onj.me/contact)
- [Donate to support development](https://onj.me/donate)

The application also has **Phonon from Gradium**, **Software catalogue** and **Donate** buttons.
Donations are optional and do not unlock features.

## Credits And Licences

By Andre Louis, with development assistance from OpenAI Codex.
Built using [Gradium's Phonon runtime](https://github.com/gradium-ai/xn-ptts),
which builds on Kyutai's Pocket TTS and Mimi. Voice metadata and recordings are
from [Gradium's catalogue](https://huggingface.co/gradium/phonon-voices).
Rate and pitch processing use [Sonic by Bill Cox](https://github.com/waywardgeek/sonic).
The Windows installer is built using [WiX Toolset](https://github.com/wixtoolset/wix).
Microsoft's [SAPI engine porting guide](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/ee431802(v=vs.85))
documents the Windows speech interface used by this product.

Application and adapter code are GPL-3.0-or-later. Phonon's runtime is MIT OR
Apache-2.0, Sonic and the voice catalogue are Apache-2.0, and the bundled
[40M multilingual model](https://huggingface.co/gradium/phonon-40m-multilingual)
is CC BY-NC 4.0, restricting commercial use. The model was repackaged for the
native runtime, not retrained. Original notices and licence texts are included
in the Licenses folder. This is an independent project, not an official or
endorsed Gradium or Microsoft product.

After the 2.0.15 runtime patches, apply these in order for 2.0.16: ptts-sentences-505-v050.patch, ptts-standards-519-521.patch, ptts-multilingual-notation.patch.

Apply ptts-polish-scores.patch and then ptts-appointment-dates.patch after the multilingual notation patch.
