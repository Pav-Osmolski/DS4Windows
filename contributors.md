# Contributors

DS4Windows is built on years of community work. This page acknowledges the
project's lineage, incorporated contributions, and the reports and testing
that help maintain this fork.

## Project lineage and maintenance

| Contributor | Contribution |
| --- | --- |
| [Jays2Kings](https://github.com/Jays2Kings) | Original DS4Windows project. |
| [Travis Nickles (Ryochan7)](https://github.com/Ryochan7) | Long-running DS4Windows development and maintenance. |
| [Schmaldeo](https://github.com/schmaldeo) | Earlier DS4Windows fork development. |
| [hbashton](https://github.com/hbashton) | Upstream DS4Windows development, VIIPER integration, audio, feedback and interface work. |
| [Pawel Osmolski (Pav-Osmolski)](https://github.com/Pav-Osmolski) | Maintenance of this fork and its matching VIIPER and DS4Updater integration. |

## Code, fixes and translations

| Contributor | Contribution |
| --- | --- |
| [SundayMoments](https://github.com/SundayMoments) | [DS5 Bridge](https://github.com/SundayMoments/DS5_Bridge): Audio Haptics processing/settings, Trigger Lab settings/percentage mapping, process-loopback activation and the DualSense artwork adaptation. See [attribution and terms](DS5-BRIDGE-NOTICE.txt). |
| [meiameiameia](https://github.com/meiameiameia) | Profile-save and rename safety, virtual-controller removal, Bluetooth disconnect and touchpad-click fixes. |
| [Tsudrat](https://github.com/Tsudrat) | [DualSense-to-DualShock 4 rumble motor order fix and regression tests (#210)](https://github.com/Pav-Osmolski/DS4Windows/pull/210). |
| [WadyJorge](https://github.com/WadyJorge) | [Revised more than 2,100 Brazilian Portuguese strings (#229)](https://github.com/Pav-Osmolski/DS4Windows/pull/229) and restored missing program and profile names in Special Actions. |
| [petemess95](https://github.com/petemess95) | Reusing the profile XML serializer to reduce profile-switching overhead. |
| [Cameron Beeley (anagnorisis2peripeteia)](https://github.com/anagnorisis2peripeteia) | OpenRGB and HidHide contributions credited upstream, plus settings, macro and profile-migration regression coverage. |
| [Gabarsolon](https://github.com/Gabarsolon) and [Remus](https://github.com/Remus) | DSX game-mod compatibility contribution and associated VIIPER packaging fixes, recorded in upstream PR #86 and its commit authorship. |

The PlayStation controller artwork includes assets from [AL2009man’s Gamepad Asset Pack](https://github.com/AL2009man/Gamepad-Asset-Pack).

Individual release entries and Git history retain further attribution. See
the [changelog](CHANGELOG.md), [upstream PR #86](https://github.com/hbashton/DS4Windows/pull/86)
and [GitHub contributor history](https://github.com/Pav-Osmolski/DS4Windows/graphs/contributors).

## Controller protocol research

| Contributor | Contribution |
| --- | --- |
| [ndeadly](https://github.com/ndeadly) | [Switch 2 controller research](https://github.com/ndeadly/switch2_controller_research), including the GameCube controller's USB descriptors, input reports and Bluetooth feature commands. |
| [SDL contributors](https://github.com/libsdl-org/SDL/graphs/contributors) | [Switch 2 HID driver](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_switch2.c), used as a reference for USB setup, trigger calibration and virtual output. |
| [Ryan Copley](https://github.com/RyanCopley) | [GameCube pairing app](https://github.com/RyanCopley/NSO-GameCube-Controller-Pairing-App), a cross-platform reference for the wireless controller. |
| [chyyran](https://github.com/chyyran) and [trevlars](https://github.com/trevlars) | Published [motion report analysis](https://gist.github.com/chyyran/76fdc5c2a3f20802266af913d44ef7b3) and [GameCube Bluetooth motion integration](https://github.com/trevlars/switch2-controllers-linux). |

[hifihedgehog’s PadForge](https://github.com/hifihedgehog/PadForge) helped the
original developers compare encoder settings and hardware traces for DualSense
Bluetooth audio. [awalol’s DS5Dongle](https://github.com/awalol/DS5Dongle)
also served as a reference for Bluetooth transport.

## Issue reports and testing

Thank you to everyone who shared reports, logs, recordings and test results.

### GitHub issues and discussions

| Contributor | Report or investigation |
| --- | --- |
| [1hezio](https://github.com/1hezio) | Reported [profile saving and DualShock 4 headset microphone problems (#80)](https://github.com/Pav-Osmolski/DS4Windows/issues/80) and [game audio bleeding into the microphone (#90)](https://github.com/Pav-Osmolski/DS4Windows/issues/90). |
| [2mg](https://github.com/2mg) | [Device Options, component controls and portable updater recovery feedback (#166)](https://github.com/Pav-Osmolski/DS4Windows/issues/166). Suggested a persistent microphone indicator and the [Check for Updates shortcut in About](https://github.com/Pav-Osmolski/DS4Windows/issues/166#issuecomment-7495177127). Reported the [USB/IP error when restarting Windows](https://github.com/Pav-Osmolski/DS4Windows/issues/166#issuecomment-8186069298). |
| [aidenbaek579-png](https://github.com/aidenbaek579-png) | [MOBAPAD M12-HD Joy-Con startup and calibration traces (#161)](https://github.com/Pav-Osmolski/DS4Windows/issues/161). |
| [AlvinKirath](https://github.com/AlvinKirath) | Shared screenshots of [a broken Startup shortcut blocking an update (#155)](https://github.com/Pav-Osmolski/DS4Windows/issues/155). |
| [argonik33-coder](https://github.com/argonik33-coder) | Compared [DualSense lightbar updates over Bluetooth and USB (#216)](https://github.com/Pav-Osmolski/DS4Windows/issues/216) across emulation modes. |
| [Basfet](https://github.com/Basfet) | [DualSense profile lightbar behaviour (#28)](https://github.com/Pav-Osmolski/DS4Windows/issues/28). |
| [bbbbbbbbxh](https://github.com/bbbbbbbbxh) | Shared logs and reproduced [DualSense Edge trigger delays (#123)](https://github.com/Pav-Osmolski/DS4Windows/issues/123) in the pause menu. |
| [bebezinho-nori](https://github.com/bebezinho-nori) | [VIIPER authentication and Xbox One / Series output diagnostics (#157)](https://github.com/Pav-Osmolski/DS4Windows/issues/157). |
| [bkoelman](https://github.com/bkoelman) | Reported [Switch 2 discovery starting with Windows Bluetooth off (#249)](https://github.com/Pav-Osmolski/DS4Windows/issues/249) and requested a way to disable it. |
| [cns00](https://github.com/cns00) | Supplied logs for intermittent virtual controller startup failures in [#66](https://github.com/Pav-Osmolski/DS4Windows/issues/66) and [upstream #153](https://github.com/hbashton/DS4Windows/issues/153). |
| [CODE-LA-LI-LU-LE-LO](https://github.com/CODE-LA-LI-LU-LE-LO) | Identified and tested the [Switch 2 Pro Controller USB revision 0101 fix (upstream #164)](https://github.com/hbashton/DS4Windows/issues/164). |
| [ctrlaltlp](https://github.com/ctrlaltlp) | Recorded how [Special Actions with slashes in their names (#99)](https://github.com/Pav-Osmolski/DS4Windows/issues/99) became disabled after saving. |
| [cyanojar](https://github.com/cyanojar) | [Axis Config scrolling and controller-readings layout (#19)](https://github.com/Pav-Osmolski/DS4Windows/issues/19). Suggested [side-by-side input and output readings (#223)](https://github.com/Pav-Osmolski/DS4Windows/issues/223) for sticks, triggers and motion. |
| [Darkii-0](https://github.com/Darkii-0) | Isolated [missing native DualSense haptics (#98)](https://github.com/Pav-Osmolski/DS4Windows/issues/98) to a disabled virtual playback device. |
| [eVenent](https://github.com/eVenent) | Tested the Generic Joystick preview on DualSense and shared [Panther XL bindings and dead zones](https://github.com/Pav-Osmolski/DS4Windows/discussions/64#discussioncomment-19154905). Proposed [virtual DualShock 3 pressure layers (#168)](https://github.com/Pav-Osmolski/DS4Windows/issues/168). Tested [DualShock 3 smoothing settings (#222)](https://github.com/Pav-Osmolski/DS4Windows/issues/222) and recommended 120 ms. Compared DsHidMini modes to investigate [reversed horizontal aiming (#234)](https://github.com/Pav-Osmolski/DS4Windows/issues/234) and [missing pitch and roll in DS4W mode (#240)](https://github.com/Pav-Osmolski/DS4Windows/issues/240). |
| [fenglidon](https://github.com/fenglidon) | Reported [DualSense input rate spikes (#139)](https://github.com/Pav-Osmolski/DS4Windows/issues/139) with three controllers connected over Bluetooth. |
| [FeTTo94](https://github.com/FeTTo94) | Reported [a brief latency spike after connecting a DualShock 4 (#142)](https://github.com/Pav-Osmolski/DS4Windows/issues/142). |
| [FL4MIN](https://github.com/FL4MIN) | Traced [repeated VIIPER startup repair prompts (#256)](https://github.com/Pav-Osmolski/DS4Windows/issues/256) to matching PC and account names. |
| [God-damnit-all](https://github.com/God-damnit-all) | Identified the Citrix USB driver and tested [portable VIIPER repair (#220)](https://github.com/Pav-Osmolski/DS4Windows/issues/220). Suggested [stronger, longer rumble for short hits (#244)](https://github.com/Pav-Osmolski/DS4Windows/issues/244). Tested the rumble fix and weak effect boost. Proposed and tested [Vertical assist (#245)](https://github.com/Pav-Osmolski/DS4Windows/discussions/245) and provided a [Button priority example (#251)](https://github.com/Pav-Osmolski/DS4Windows/discussions/251) for BlazBlue Entropy Effect. |
| [gubbywumpus](https://github.com/gubbywumpus) | [DualSense Edge paddle and Fn button mapping feedback (#159)](https://github.com/Pav-Osmolski/DS4Windows/issues/159). Investigated [Joy-Con 2 slot activation (#48)](https://github.com/Pav-Osmolski/DS4Windows/issues/48) after restoring old backups. |
| [HRTMC](https://github.com/HRTMC) | [DS3 disconnect/reconnect and backend cleanup (#25)](https://github.com/Pav-Osmolski/DS4Windows/issues/25), [virtual touchpad clicks (#194)](https://github.com/Pav-Osmolski/DS4Windows/issues/194) and [DsHidMini motion comparisons (#200)](https://github.com/Pav-Osmolski/DS4Windows/issues/200). |
| [Hugs288](https://github.com/Hugs288) | [Automatic stick recalibration report covering multiple entry points (#201)](https://github.com/Pav-Osmolski/DS4Windows/issues/201). |
| [IdanHero](https://github.com/IdanHero) | [Display sleep during controller use (#211)](https://github.com/Pav-Osmolski/DS4Windows/issues/211). |
| [Jaashin](https://github.com/Jaashin) | [Wired DualSense Audio Haptics logs and testing across rumble modes (#197)](https://github.com/Pav-Osmolski/DS4Windows/issues/197). |
| [Jobima1st](https://github.com/Jobima1st) | [USB/IP compatibility (#4)](https://github.com/Pav-Osmolski/DS4Windows/issues/4). |
| [jrnunes82](https://github.com/jrnunes82) | [Windows Code Integrity events for a VIIPER startup failure (upstream #161)](https://github.com/hbashton/DS4Windows/issues/161). |
| [Julinkk](https://github.com/Julinkk) | [Switch 2 GameCube Controller USB and Bluetooth testing, pairing reference and Bluetooth idle shut-off suggestion (#154)](https://github.com/Pav-Osmolski/DS4Windows/issues/154). Shared captures of [delayed Bluetooth grip haptics (#164)](https://github.com/Pav-Osmolski/DS4Windows/issues/164) and reproduced the delay with a second DualSense on another PC. |
| [jusseppe88](https://github.com/jusseppe88) | [Compared Bluetooth timing with one and four DualSense controllers (#209)](https://github.com/Pav-Osmolski/DS4Windows/issues/209). |
| [KashifRehmanPK](https://github.com/KashifRehmanPK) | [USB DualSense speaker cutout when applying a profile (#169)](https://github.com/Pav-Osmolski/DS4Windows/issues/169). |
| [LostYellowGamer](https://github.com/LostYellowGamer) | [Macro and stick-to-mouse timing reports (#152)](https://github.com/Pav-Osmolski/DS4Windows/issues/152), [macro editor feedback (#171)](https://github.com/Pav-Osmolski/DS4Windows/issues/171) and [OSC mapped button request and test script (#172)](https://github.com/Pav-Osmolski/DS4Windows/issues/172). [Keyboard triggers for Special Actions (#198)](https://github.com/Pav-Osmolski/DS4Windows/issues/198), [macro tap timing (#177)](https://github.com/Pav-Osmolski/DS4Windows/issues/177), [macro editor window persistence (#180)](https://github.com/Pav-Osmolski/DS4Windows/issues/180) and [OSC touchpad clicks (#207)](https://github.com/Pav-Osmolski/DS4Windows/issues/207). Requested [upper and multi-touch controls for OSC](https://github.com/Pav-Osmolski/DS4Windows/releases/tag/5.0.104). |
| [MariolloPL](https://github.com/MariolloPL) | Requested [an adjustable gyro deadband (#121)](https://github.com/Pav-Osmolski/DS4Windows/issues/121) for virtual DualSense passthrough. |
| [Masterload1975](https://github.com/Masterload1975) | [Special Actions profile saving (#33)](https://github.com/Pav-Osmolski/DS4Windows/issues/33) and [firmware update shortcut suggestion (#187)](https://github.com/Pav-Osmolski/DS4Windows/issues/187). Followed up on [action names containing slashes (#99)](https://github.com/Pav-Osmolski/DS4Windows/issues/99) and compared [Bluetooth input rates (#139)](https://github.com/Pav-Osmolski/DS4Windows/issues/139) across versions. |
| [mooms06](https://github.com/mooms06) | Reported that [updating DS4Windows reset the update interval to one day (#257)](https://github.com/Pav-Osmolski/DS4Windows/issues/257). |
| [mrmetal8](https://github.com/mrmetal8) | [DualSense USB Audio Haptics profile, playback logs and retests (#167)](https://github.com/Pav-Osmolski/DS4Windows/issues/167). |
| [nachocheese-boop](https://github.com/nachocheese-boop) | Reported [Bluetooth input pauses with Game Bar and the touchpad mouse (#107)](https://github.com/Pav-Osmolski/DS4Windows/issues/107). |
| [nben](https://github.com/nben) | Requested a [live lightbar colour preview (#116)](https://github.com/Pav-Osmolski/DS4Windows/issues/116). Tested the [gyro direction fix (upstream #154)](https://github.com/hbashton/DS4Windows/issues/154) and shared calibration data. |
| [pawrequest](https://github.com/pawrequest) | [VIIPER port conflict logs (#190)](https://github.com/Pav-Osmolski/DS4Windows/issues/190), [Overview gyro calibration shortcut (#173)](https://github.com/Pav-Osmolski/DS4Windows/issues/173) and [calibration result feedback (#174)](https://github.com/Pav-Osmolski/DS4Windows/issues/174). Proposed [comparing two profiles (#225)](https://github.com/Pav-Osmolski/DS4Windows/issues/225) to spot differences in their settings. |
| [Pejochan](https://github.com/Pejochan) | Reproduced [asymmetric stick anti-deadzones (#217)](https://github.com/Pav-Osmolski/DS4Windows/issues/217) and showed how [response curves changed the configured minimum (#218)](https://github.com/Pav-Osmolski/DS4Windows/issues/218). Compared [custom and built-in stick curves (#246)](https://github.com/Pav-Osmolski/DS4Windows/issues/246). |
| [philtuff](https://github.com/philtuff) | [Light and Heavy rumble test reproduction (#185)](https://github.com/Pav-Osmolski/DS4Windows/issues/185). |
| [Raine-07](https://github.com/Raine-07) | Compared controllers to investigate [reversed horizontal gyro input (upstream #154)](https://github.com/hbashton/DS4Windows/issues/154). |
| [Rings4](https://github.com/Rings4) | Supplied the Windows build, Setup log and Event Viewer errors for [the Windows 10 startup failure (#254)](https://github.com/Pav-Osmolski/DS4Windows/issues/254). |
| [RLX2024](https://github.com/RLX2024) | Reported [tray icon failures after Windows resumed from sleep (#141)](https://github.com/Pav-Osmolski/DS4Windows/issues/141). |
| [rudey123](https://github.com/rudey123) | [USB/IP migration and retained-device diagnostics (#20)](https://github.com/Pav-Osmolski/DS4Windows/issues/20). |
| [soredake](https://github.com/soredake) | Suggested [a separate Start menu shortcut option (upstream #157)](https://github.com/hbashton/DS4Windows/issues/157) for the installer. |
| [up2urheadlights](https://github.com/up2urheadlights) | Helped clarify [DS5 Bridge attribution with SundayMoments (PR #134)](https://github.com/Pav-Osmolski/DS4Windows/pull/134). |
| [VenomCARNAGE122](https://github.com/VenomCARNAGE122) | [Windows 10 Pro 22H2 report (#138)](https://github.com/Pav-Osmolski/DS4Windows/issues/138). |
| [vipsnt8-commits](https://github.com/vipsnt8-commits) | Reported that [DualSense lightbar colour changes did not appear immediately (#216)](https://github.com/Pav-Osmolski/DS4Windows/issues/216) over Bluetooth. |
| [VoxiBe](https://github.com/VoxiBe) | [VIIPER setup verification during an update and a clean install (#193)](https://github.com/Pav-Osmolski/DS4Windows/issues/193). |

### Reddit reports and suggestions

| Contributor | Report or investigation |
| --- | --- |
| [u/AEKarim](https://www.reddit.com/user/AEKarim/) | Suggested [an adjustable minimum swipe distance](https://www.reddit.com/r/DS4Windows/comments/1xqe2sp/ds4_touch_pad_swipesensitivity/) to [prevent accidental touchpad actions (#117)](https://github.com/Pav-Osmolski/DS4Windows/pull/117). |
| [u/Afraid_Moose596](https://www.reddit.com/user/Afraid_Moose596/) | Reported intermittent Forza Motorsport dropouts and shared logs that helped investigate delayed rumble feedback in [DS4Windows #188](https://github.com/Pav-Osmolski/DS4Windows/pull/188) and [VIIPER #17](https://github.com/Pav-Osmolski/VIIPER/pull/17). |
| [u/d3boshy](https://www.reddit.com/user/d3boshy/) | Requested [adjustable frequency filters for Audio Haptics (#52)](https://github.com/Pav-Osmolski/DS4Windows/pull/52). |
| [u/Forward-Hand-7254](https://www.reddit.com/user/Forward-Hand-7254/) | Shared both installer logs to help diagnose [a missing USB/IP driver service (#236)](https://github.com/Pav-Osmolski/DS4Windows/pull/236). |
| [u/hecatonchires266](https://www.reddit.com/user/hecatonchires266/) | Helped diagnose [disabled controller audio devices (#233)](https://github.com/Pav-Osmolski/DS4Windows/pull/233) and [playback resets with Boom Audio (#235)](https://github.com/Pav-Osmolski/DS4Windows/pull/235). Compared DualSense and Xbox 360 emulation across games to isolate [Audio Haptics dropouts (#236)](https://github.com/Pav-Osmolski/DS4Windows/pull/236). |
| [u/JoeRLL](https://www.reddit.com/user/JoeRLL/) | Reported that [HidHide could leave controllers hidden after an interrupted session (#125)](https://github.com/Pav-Osmolski/DS4Windows/pull/125). |
| [u/Keystone777](https://www.reddit.com/user/Keystone777/) | Asked about [startup speed and disk usage (#204)](https://github.com/Pav-Osmolski/DS4Windows/pull/204). |
| [u/KirkyV](https://www.reddit.com/user/KirkyV/) | Suggested reopening DS4Windows automatically after an update so controller users could finish without a mouse. See [DS4Windows #221](https://github.com/Pav-Osmolski/DS4Windows/pull/221) and [DS4Updater #8](https://github.com/Pav-Osmolski/DS4Updater/pull/8). |
| [u/MusicInTheAir55](https://www.reddit.com/user/MusicInTheAir55/) | Reported [missing Special Action assignments after migrating from Ryochan7 (#228)](https://github.com/Pav-Osmolski/DS4Windows/pull/228) and suggested consistent row heights. Also suggested [sorting and filtering enabled actions (#230)](https://github.com/Pav-Osmolski/DS4Windows/pull/230). |
| [u/pinn73](https://www.reddit.com/user/pinn73/) | Reported [profile switching problems with the DualSense mute button and two-finger swipes (#96)](https://github.com/Pav-Osmolski/DS4Windows/pull/96). |
| [u/Royal-Engineering614](https://www.reddit.com/user/Royal-Engineering614/) | Reported [silent Bluetooth battery alerts (#236)](https://github.com/Pav-Osmolski/DS4Windows/pull/236) on a DualShock 4 and shared a log. |
| [u/SekiroDeity](https://www.reddit.com/user/SekiroDeity/) | [Reported the yellow DualSense lightbar at Bluetooth startup](https://www.reddit.com/r/DS4Windows/comments/1yftppk/comment/19tvjelvncshx/) and shared a workaround that helped [restore the profile colour after startup (#191)](https://github.com/Pav-Osmolski/DS4Windows/pull/191). |
| [u/soxed](https://www.reddit.com/user/soxed/) | Reported that [the DualShock 4 lightbar kept flashing after DS4Windows closed (#231)](https://github.com/Pav-Osmolski/DS4Windows/pull/231). |
| [u/Tetsujin_MK](https://www.reddit.com/user/Tetsujin_MK/) | [Reported VIIPER’s 401 error on a standard Windows account](https://www.reddit.com/r/DS4Windows/comments/1y6tabp/comment/19u2otxvij2yo/), shared logs and tested [the authentication repair and startup prompts (#204)](https://github.com/Pav-Osmolski/DS4Windows/pull/204). |
| [u/Unlucky-Layer5689](https://www.reddit.com/user/Unlucky-Layer5689/) | Tested VIIPER setup and shared diagnostics for [backend and USB/IP installation checks (#215)](https://github.com/Pav-Osmolski/DS4Windows/pull/215). |
| [u/WingQWERTY](https://www.reddit.com/user/WingQWERTY/) | Confirmed that [the Bluetooth mute light could fall out of sync with Windows (#224)](https://github.com/Pav-Osmolski/DS4Windows/pull/224). Traced microphone dropouts to [controller reconnections (#230)](https://github.com/Pav-Osmolski/DS4Windows/pull/230) and [profile switches (#235)](https://github.com/Pav-Osmolski/DS4Windows/pull/235). |

These credits acknowledge participation in the reports; they do not imply
that each person validated every fix or release.

## Nefarius and the controller ecosystem

Special thanks to [Nefarius](https://github.com/nefarius) for his foundational
contributions to Windows controller software. His [ViGEm project](https://github.com/nefarius/ViGEmBus)
powered virtual-controller output in earlier DS4Windows versions, and
[HidHide](https://github.com/nefarius/HidHide) helps prevent double input in
this fork by hiding physical controllers from games.

DS4Windows now uses VIIPER (DS4Windows fork) for virtual-controller output.
If you’ve benefited from Nefarius’s work,
please consider [supporting his projects](https://docs.nefarius.at/Donations/).

## Earlier DS4Windows contributors

The following names are preserved from the inherited contributor list.
Travis Nickles (Ryochan7) is credited above. This historical list is not an
exhaustive record of every code, translation, documentation or testing contribution.

| Contributor | Contributor | Contributor | Contributor |
| --- | --- | --- | --- |
| Adamsw72 | Ahmed | AnessZurba | avsha114 |
| Axroxx | bernspedras | carloshbcabral | christranq |
| CrazyHPi | DandelionSprout | dante38 | Denellyne |
| DerGoogler | dezerving | dondrakon | dpearson2699 |
| DraakjeYoblama | eemijun | EnzoChaussivert | Flo082002 |
| firodj | Geroyuni | GreySole | Haamar |
| h1nnak | hpesoj | jdanders | jdfeng |
| jmg2k | joaopedrogomes | justalemon | jyc001 |
| Kamilczak020 | Kanuan | Кладовая | Korney Czukowski (czukowski) |
| kurtanr | Leonardo Melati (Leomelati) | major-sanyi | MakiseKurisu |
| markguleno | mayawei | mika-n | MikeCZ23 |
| nefarius | nelitow | Oliver-Noah | olokos |
| onuralpyilkin | PaulWentzel | peter9811 | Rajko Stojadinovic (rajkosto) |
| RedDevilus | RobbyCBennett | RokasKil | sabihoshi |
| Samzyre | SakifX9 | Sander0542 | shikulja |
| sitiom | SyaoranChang | sergejkiller | SteelShot |
| stryblt | sunnyqeen | taolatao147 | toshixm |
| tpneill | TRARS | trlef19 | V-Olk |
| wingfixer | xAdler | xLive | xrossb |
| Ygov | Yohoki | Yuki-nyan |  |

## Related projects and third-party credits

Thanks to [Alia5 / Peter Repukat](https://github.com/Alia5) and the
[upstream VIIPER contributors](https://github.com/Alia5/VIIPER). Alia5
suggested showing the exact build of [VIIPER (DS4Windows fork)](https://github.com/Pav-Osmolski/VIIPER)
in Settings and logs. His [upstream logging fix](https://github.com/Alia5/VIIPER/commit/642c8a3dea3e7b2b3320a6df451edec0692f9c96)
also keeps device and connection details visible in coloured console output.

Thanks also to the maintainers of USB/IP, HidHide, FakerInput and the other
libraries and assets used here. See [NOTICE.txt](NOTICE.txt) for project
credits, licences and component notices.
