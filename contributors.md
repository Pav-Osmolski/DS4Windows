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

## Incorporated code and fixes

| Contributor | Contribution |
| --- | --- |
| [SundayMoments](https://github.com/SundayMoments) | [DS5 Bridge](https://github.com/SundayMoments/DS5_Bridge): Audio Haptics processing/settings, Trigger Lab settings/percentage mapping, process-loopback activation and the DualSense artwork adaptation. See [attribution and terms](DS5-BRIDGE-NOTICE.txt). |
| [meiameiameia](https://github.com/meiameiameia) | Profile-save and rename safety, virtual-controller removal, Bluetooth disconnect and touchpad-click fixes. |
| [Tsudrat](https://github.com/Tsudrat) | [DualSense-to-DualShock 4 rumble motor order fix and regression tests (#210)](https://github.com/Pav-Osmolski/DS4Windows/pull/210). |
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

## Issue reports and testing

Thanks to the people who supplied reports, logs, recordings and follow-up
testing for this fork:

| Contributor | Report or investigation |
| --- | --- |
| [Jobima1st](https://github.com/Jobima1st) | [USB/IP compatibility (#4)](https://github.com/Pav-Osmolski/DS4Windows/issues/4). |
| [cyanojar](https://github.com/cyanojar) | [Axis Config scrolling and controller-readings layout (#19)](https://github.com/Pav-Osmolski/DS4Windows/issues/19). |
| [rudey123](https://github.com/rudey123) | [USB/IP migration and retained-device diagnostics (#20)](https://github.com/Pav-Osmolski/DS4Windows/issues/20). |
| [HRTMC](https://github.com/HRTMC) | [DS3 disconnect/reconnect and backend cleanup (#25)](https://github.com/Pav-Osmolski/DS4Windows/issues/25), [virtual touchpad clicks (#194)](https://github.com/Pav-Osmolski/DS4Windows/issues/194) and [DsHidMini motion comparisons (#200)](https://github.com/Pav-Osmolski/DS4Windows/issues/200). |
| [Basfet](https://github.com/Basfet) | [DualSense profile lightbar behaviour (#28)](https://github.com/Pav-Osmolski/DS4Windows/issues/28). |
| [Masterload1975](https://github.com/Masterload1975) | [Special Actions profile saving (#33)](https://github.com/Pav-Osmolski/DS4Windows/issues/33) and [firmware update shortcut suggestion (#187)](https://github.com/Pav-Osmolski/DS4Windows/issues/187). |
| [Julinkk](https://github.com/Julinkk) | [Switch 2 GameCube Controller USB and Bluetooth testing, pairing reference and Bluetooth idle shut-off suggestion (#154)](https://github.com/Pav-Osmolski/DS4Windows/issues/154). |
| [eVenent](https://github.com/eVenent) | Tested the Generic Joystick preview on DualSense and shared [Panther XL bindings and dead zones](https://github.com/Pav-Osmolski/DS4Windows/discussions/64#discussioncomment-19154905). Proposed [virtual DualShock 3 pressure layers (#168)](https://github.com/Pav-Osmolski/DS4Windows/issues/168). |
| [2mg](https://github.com/2mg) | [Device Options, component controls and portable updater recovery feedback (#166)](https://github.com/Pav-Osmolski/DS4Windows/issues/166). |
| [aidenbaek579-png](https://github.com/aidenbaek579-png) | [MOBAPAD M12-HD Joy-Con startup and calibration traces (#161)](https://github.com/Pav-Osmolski/DS4Windows/issues/161). |
| [Deepfake66](https://github.com/Deepfake66) | [VIIPER authentication and Xbox One / Series output diagnostics (#157)](https://github.com/Pav-Osmolski/DS4Windows/issues/157). |
| [gubbywumpus](https://github.com/gubbywumpus) | [DualSense Edge paddle and Fn button mapping feedback (#159)](https://github.com/Pav-Osmolski/DS4Windows/issues/159). |
| [helloeaw](https://github.com/helloeaw) | [Macro and stick-to-mouse timing reports (#152)](https://github.com/Pav-Osmolski/DS4Windows/issues/152), [macro editor feedback (#171)](https://github.com/Pav-Osmolski/DS4Windows/issues/171) and [OSC mapped button request and test script (#172)](https://github.com/Pav-Osmolski/DS4Windows/issues/172). |
| [Hugs288](https://github.com/Hugs288) | [Automatic stick recalibration report covering multiple entry points (#201)](https://github.com/Pav-Osmolski/DS4Windows/issues/201). |
| [IdanHero](https://github.com/IdanHero) | [Display sleep during controller use (#211)](https://github.com/Pav-Osmolski/DS4Windows/issues/211). |
| [Jaashin](https://github.com/Jaashin) | [Wired DualSense Audio Haptics logs and testing across rumble modes (#197)](https://github.com/Pav-Osmolski/DS4Windows/issues/197). |
| [jrnunes82](https://github.com/jrnunes82) | [Windows Code Integrity events for a VIIPER startup failure (upstream #161)](https://github.com/hbashton/DS4Windows/issues/161). |
| [jusseppe88](https://github.com/jusseppe88) | [Compared Bluetooth timing with one and four DualSense controllers (#209)](https://github.com/Pav-Osmolski/DS4Windows/issues/209). |
| [KashifRehmanPK](https://github.com/KashifRehmanPK) | [USB DualSense speaker cutout when applying a profile (#169)](https://github.com/Pav-Osmolski/DS4Windows/issues/169). |
| [LostYellowGamer](https://github.com/LostYellowGamer) | [Keyboard triggers for Special Actions (#198)](https://github.com/Pav-Osmolski/DS4Windows/issues/198), [macro tap timing (#177)](https://github.com/Pav-Osmolski/DS4Windows/issues/177), [macro editor window persistence (#180)](https://github.com/Pav-Osmolski/DS4Windows/issues/180) and [OSC touchpad clicks (#207)](https://github.com/Pav-Osmolski/DS4Windows/issues/207). |
| [mrmetal8](https://github.com/mrmetal8) | [DualSense USB Audio Haptics profile, playback logs and retests (#167)](https://github.com/Pav-Osmolski/DS4Windows/issues/167). |
| [pawrequest](https://github.com/pawrequest) | [VIIPER port conflict logs (#190)](https://github.com/Pav-Osmolski/DS4Windows/issues/190), [Overview gyro calibration shortcut (#173)](https://github.com/Pav-Osmolski/DS4Windows/issues/173) and [calibration result feedback (#174)](https://github.com/Pav-Osmolski/DS4Windows/issues/174). |
| [philtuff](https://github.com/philtuff) | [Light and Heavy rumble test reproduction (#185)](https://github.com/Pav-Osmolski/DS4Windows/issues/185). |
| [VenomCARNAGE122](https://github.com/VenomCARNAGE122) | [Windows 10 Pro 22H2 report (#138)](https://github.com/Pav-Osmolski/DS4Windows/issues/138). |
| [VoxiBe](https://github.com/VoxiBe) | [VIIPER setup verification during an update and a clean install (#193)](https://github.com/Pav-Osmolski/DS4Windows/issues/193). |
| [u/Afraid_Moose596](https://www.reddit.com/user/Afraid_Moose596/) | Reported intermittent Forza Motorsport dropouts and shared DS4Windows and VIIPER logs. |
| [u/Keystone777](https://www.reddit.com/user/Keystone777/) | Asked about startup speed and disk usage. |
| [u/SekiroDeity](https://www.reddit.com/user/SekiroDeity/) | [Reported the yellow DualSense lightbar at Bluetooth startup and shared a profile-switch workaround](https://www.reddit.com/r/DS4Windows/comments/1yftppk/comment/19tvjelvncshx/). |
| [u/Tetsujin_MK](https://www.reddit.com/user/Tetsujin_MK/) | [Reported VIIPER's 401 on a standard Windows account](https://www.reddit.com/r/DS4Windows/comments/1y6tabp/comment/19u2otxvij2yo/), shared logs and tested the repair and startup prompts. |

These credits acknowledge participation in the reports; they do not imply
that each person validated every fix or release.

## Nefarius and the controller ecosystem

Special thanks to [Nefarius](https://github.com/nefarius) for his foundational
contributions to Windows controller software. His [ViGEm project](https://github.com/nefarius/ViGEmBus)
powered virtual-controller output in earlier DS4Windows versions, and
[HidHide](https://github.com/nefarius/HidHide) helps prevent double input in
this fork by hiding physical controllers from games.

This fork now uses VIIPER for virtual-controller output, while continuing to
benefit from the wider ecosystem he helped build. If his work has helped you,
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

Thanks also to [Alia5 / Peter Repukat](https://github.com/Alia5), the VIIPER
contributors, and the maintainers of USB/IP, HidHide, FakerInput and the other
libraries and assets used here. Their project credits, licenses and component
notices are indexed in [NOTICE.txt](NOTICE.txt).
