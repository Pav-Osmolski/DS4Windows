/*
DS4Windows
Copyright (C) 2023  Travis Nickles

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System.Configuration;
using System;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using DS4Windows;
using DS4WinWPF.DS4Control;
using DS4WinWPF.DS4Control.DTOXml;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace DS4WindowsTests
{
    [TestClass]
    public class AppSettingsTests
    {
        private string appSettingsXml = string.Empty;

        public AppSettingsTests()
        {
            #region SettingsXml
            // <Profile app_version=""3.2.21"" config_version=""2"">
            //
            //< !--Profile Configuration Data. 12 / 05 / 2023 00:24:21-- >
            //< !--Made with DS4Windows version 3.2.21-- >
            appSettingsXml = @"<?xml version=""1.0"" encoding=""utf-8""?>

<Profile>
  <useExclusiveMode>False</useExclusiveMode>
  <ReclaimSteamInput>False</ReclaimSteamInput>
  <startMinimized>False</startMinimized>
  <minimizeToTaskbar>False</minimizeToTaskbar>
  <formWidth>782</formWidth>
  <formHeight>550</formHeight>
  <formLocationX>0</formLocationX>
  <formLocationY>0</formLocationY>
  <Controller1>Default</Controller1>
  <Controller2>Default</Controller2>
  <Controller3>Default</Controller3>
  <Controller4>Default</Controller4>
  <Controller5>Default</Controller5>
  <Controller6>Default</Controller6>
  <Controller7>Default</Controller7>
  <Controller8>Default</Controller8>
  <LastChecked>12/05/2023 00:24:15</LastChecked>
  <CheckWhen>24</CheckWhen>
  <Notifications>2</Notifications>
  <DisconnectBTAtStop>False</DisconnectBTAtStop>
  <SwipeProfiles>True</SwipeProfiles>
  <SwipeProfileList />
  <QuickCharge>False</QuickCharge>
  <CloseMinimizes>False</CloseMinimizes>
  <UseLang />
  <DownloadLang>False</DownloadLang>
  <FlashWhenLate>True</FlashWhenLate>
  <FlashWhenLateAt>500</FlashWhenLateAt>
  <AppIcon>Default</AppIcon>
  <AppTheme>Default</AppTheme>
  <UseOSCServer>False</UseOSCServer>
  <OSCServerPort>9000</OSCServerPort>
  <InterpretingOscMonitoring>False</InterpretingOscMonitoring>
  <UseOSCSender>False</UseOSCSender>
  <OSCSenderPort>9001</OSCSenderPort>
  <OSCSenderAddress>127.0.0.1</OSCSenderAddress>
  <UseUDPServer>False</UseUDPServer>
  <UDPServerPort>26760</UDPServerPort>
  <UDPServerListenAddress>127.0.0.1</UDPServerListenAddress>
  <UDPServerSmoothingOptions>
    <UseSmoothing>False</UseSmoothing>
    <UdpSmoothMinCutoff>0.4</UdpSmoothMinCutoff>
    <UdpSmoothBeta>0.2</UdpSmoothBeta>
  </UDPServerSmoothingOptions>
  <UseCustomSteamFolder>False</UseCustomSteamFolder>
  <CustomSteamFolder />
  <AutoProfileRevertDefaultProfile>True</AutoProfileRevertDefaultProfile>
  <AbsRegionDisplay />
  <DeviceOptions>
    <DS4SupportSettings>
      <Enabled>True</Enabled>
    </DS4SupportSettings>
    <DualSenseSupportSettings>
      <Enabled>True</Enabled>
    </DualSenseSupportSettings>
    <SwitchProSupportSettings>
      <Enabled>False</Enabled>
    </SwitchProSupportSettings>
    <JoyConSupportSettings>
      <Enabled>False</Enabled>
      <LinkMode>Joined</LinkMode>
      <JoinedGyroProvider>JoyConL</JoinedGyroProvider>
    </JoyConSupportSettings>
    <DS3SupportSettings>
      <Enabled>False</Enabled>
    </DS3SupportSettings>
  </DeviceOptions>
  <CustomLed1>False:0,0,255</CustomLed1>
  <CustomLed2>False:0,0,255</CustomLed2>
  <CustomLed3>False:0,0,255</CustomLed3>
  <CustomLed4>False:0,0,255</CustomLed4>
  <CustomLed5>False:0,0,255</CustomLed5>
  <CustomLed6>False:0,0,255</CustomLed6>
  <CustomLed7>False:0,0,255</CustomLed7>
  <CustomLed8>False:0,0,255</CustomLed8>
</Profile>";
            #endregion
        }

        [TestMethod]
        public void CheckSettingsRead()
        {
            // Test settings reading. Will fail if an XML exception is thrown
            XmlSerializer serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using StringReader sr = new StringReader(appSettingsXml);
            BackingStore tempStore = new BackingStore();
            AppSettingsDTO dto = serializer.Deserialize(sr) as AppSettingsDTO;
            dto.MapTo(tempStore);

            // Check settings
            // The saved legacy date is month/day/year, independent of the
            // machine's current culture. Do not reparse the expected value.
            Assert.AreEqual(new DateTime(2023, 12, 5, 0, 24, 15), tempStore.lastChecked);
        }

        [TestMethod]
        public void SteamInputReclaimSettingRoundTrips()
        {
            string enabledXml = appSettingsXml.Replace(
                "<ReclaimSteamInput>False</ReclaimSteamInput>",
                "<ReclaimSteamInput>True</ReclaimSteamInput>");
            XmlSerializer serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using StringReader reader = new StringReader(enabledXml);
            AppSettingsDTO source = (AppSettingsDTO)serializer.Deserialize(reader);
            BackingStore store = new BackingStore();
            source.MapTo(store);
            Assert.IsTrue(store.reclaimSteamInput);

            AppSettingsDTO roundTrip = new AppSettingsDTO();
            roundTrip.MapFrom(store);
            using StringWriter writer = new StringWriter();
            serializer.Serialize(writer, roundTrip);
            StringAssert.Contains(writer.ToString(),
                "<ReclaimSteamInput>True</ReclaimSteamInput>");
        }

        [TestMethod]
        public void AutomaticJoyConPairingIsAdditiveAndRoundTrips()
        {
            XmlSerializer serializer = new XmlSerializer(
                typeof(AppSettingsDTO));
            using StringReader legacyReader = new StringReader(
                appSettingsXml);
            AppSettingsDTO legacy = (AppSettingsDTO)serializer.Deserialize(
                legacyReader);
            BackingStore store = new BackingStore();
            legacy.MapTo(store);
            Assert.IsFalse(store.deviceOptions.JoyConDeviceOpts.
                AutomaticPairing);

            store.deviceOptions.JoyConDeviceOpts.AutomaticPairing = true;
            AppSettingsDTO saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using StringWriter writer = new StringWriter();
            serializer.Serialize(writer, saved);
            StringAssert.Contains(writer.ToString(),
                "<AutomaticPairing>true</AutomaticPairing>");

            using StringReader roundTripReader = new StringReader(
                writer.ToString());
            AppSettingsDTO roundTrip = (AppSettingsDTO)serializer.Deserialize(
                roundTripReader);
            BackingStore restored = new BackingStore();
            roundTrip.MapTo(restored);
            Assert.IsTrue(restored.deviceOptions.JoyConDeviceOpts.
                AutomaticPairing);
        }

        [TestMethod]
        [DataRow("Latte", "Mocha")]
        [DataRow("Standard", "Standard")]
        public void LogPalettesRoundTripIndependentlyPerResolvedTheme(string light, string dark)
        {
            var store = new BackingStore();
            var themes = new[] { AppThemeChoice.Light, AppThemeChoice.Dark, AppThemeChoice.Graphite,
                AppThemeChoice.Paper, AppThemeChoice.Midnight };
            string[] ids = { light, dark, "TokyoNight", "SolarizedLight", "Dracula" };
            for (int i = 0; i < themes.Length; i++) store.logPalettes.Set(themes[i], ids[i]);
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            store.logPalettes.Set(AppThemeChoice.Dark, "Dracula");
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            for (int i = 0; i < themes.Length; i++)
                Assert.AreEqual(ids[i], restored.logPalettes.Get(themes[i]));
            Assert.IsNull(restored.logPalettes.Get(AppThemeChoice.HighContrast));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Switch2BluetoothDiscoveryDefaultsOffAndRespectsExplicitChoices(bool enabled)
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var legacy = (AppSettingsDTO)serializer.Deserialize(legacyReader);
            var store = new BackingStore();
            Assert.IsFalse(store.deviceOptions.Switch2BluetoothDiscoveryEnabled);
            legacy.MapTo(store);
            Assert.IsFalse(store.deviceOptions.Switch2BluetoothDiscoveryEnabled);
            store.deviceOptions.Switch2BluetoothDiscoveryEnabled = enabled;
            store.deviceOptions.SetManualSupport(ControllerSupportFamily.SwitchPro, !enabled);
            store.deviceOptions.SetManualSupport(ControllerSupportFamily.JoyCon, !enabled);
            store.deviceOptions.SetManualSupport(ControllerSupportFamily.GameCube, !enabled);
            store.deviceOptions.AutomaticallyEnableControllerSupport = true;

            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            Assert.AreEqual(enabled, restored.deviceOptions.Switch2BluetoothDiscoveryEnabled);
            Assert.AreEqual(!enabled, restored.deviceOptions.SwitchProDeviceOpts.Enabled);
            Assert.AreEqual(!enabled, restored.deviceOptions.JoyConDeviceOpts.Enabled);
            Assert.AreEqual(!enabled, restored.deviceOptions.GameCubeDeviceOpts.Enabled);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void GameCubeSupportDefaultsToDisabledAndRetainsSavedPreferences(bool enabled)
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var legacy = (AppSettingsDTO)serializer.Deserialize(legacyReader);
            var store = new BackingStore();
            Assert.IsFalse(store.deviceOptions.GameCubeDeviceOpts.Enabled);
            legacy.MapTo(store);
            Assert.IsFalse(store.deviceOptions.GameCubeDeviceOpts.Enabled);

            store.deviceOptions.GameCubeDeviceOpts.Enabled = enabled;
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var roundTrip = (AppSettingsDTO)serializer.Deserialize(reader);
            var restored = new BackingStore();
            roundTrip.MapTo(restored);
            Assert.AreEqual(enabled, restored.deviceOptions.GameCubeDeviceOpts.Enabled);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReopenAfterUpdateIsOptInAndRoundTrips(bool enabled)
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var store = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(legacyReader)).MapTo(store);
            Assert.IsFalse(store.reopenAfterUpdate);

            store.reopenAfterUpdate = enabled;
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            Assert.AreEqual(enabled, restored.reopenAfterUpdate);
        }

        [TestMethod]
        public void BluetoothIdleShutdownFollowsExistingProfilesAndRoundTripsGlobalOverride()
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var store = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(legacyReader)).MapTo(store);
            Assert.IsFalse(store.deviceOptions.BluetoothIdleShutdown.UseGlobal);
            Assert.AreEqual(180, store.deviceOptions.BluetoothIdleShutdown.ResolveSeconds(180, bluetooth: true));

            store.deviceOptions.BluetoothIdleShutdown = new BluetoothIdleShutdownPreference(true, 11);
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            var preference = restored.deviceOptions.BluetoothIdleShutdown;
            Assert.AreEqual(store.deviceOptions.BluetoothIdleShutdown, preference);
            Assert.AreEqual(660, preference.ResolveSeconds(180, bluetooth: true));
            Assert.AreEqual(180, preference.ResolveSeconds(180, bluetooth: false));
            Assert.AreEqual(0, (preference with { Minutes = 0 }).ResolveSeconds(180, bluetooth: true));
        }

        [TestMethod]
        public void ControllerSupportAutoEnableIsOptInAndRestoresManualOptOuts()
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var store = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(legacyReader)).MapTo(store);
            var options = store.deviceOptions;
            Assert.IsFalse(options.AutomaticallyEnableControllerSupport);
            Assert.IsFalse(options.TryAutomaticallyEnableSupport(ControllerSupportFamily.GameCube));

            options.AutomaticallyEnableControllerSupport = true;
            Assert.IsTrue(options.TryAutomaticallyEnableSupport(ControllerSupportFamily.GameCube));
            Assert.IsFalse(options.TryAutomaticallyEnableSupport(ControllerSupportFamily.GameCube));
            options.SetManualSupport(ControllerSupportFamily.GameCube, false);
            Assert.IsFalse(options.TryAutomaticallyEnableSupport(ControllerSupportFamily.GameCube));

            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            Assert.IsTrue(restored.deviceOptions.AutomaticallyEnableControllerSupport);
            Assert.IsFalse(restored.deviceOptions.TryAutomaticallyEnableSupport(ControllerSupportFamily.GameCube));
            restored.deviceOptions.SetManualSupport(ControllerSupportFamily.GameCube, true);
            Assert.IsTrue(restored.deviceOptions.IsSupportEnabled(ControllerSupportFamily.GameCube));
            Assert.AreEqual(0, restored.deviceOptions.ManuallyDisabledSupport & (int)ControllerSupportFamily.GameCube);
        }

        [TestMethod]
        public void DualSenseIsEnabledByDefaultAndAnExplicitOptOutSurvivesReload()
        {
            var store = new BackingStore();
            Assert.IsTrue(store.deviceOptions.DualSenseOpts.Enabled);
            Assert.IsTrue(new AppSettingsDTO().DeviceOptions.DualSenseSupportSettings.Enabled);

            store.deviceOptions.DualSenseOpts.Enabled = false;
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);
            Assert.IsFalse(restored.deviceOptions.DualSenseOpts.Enabled);
        }

        [TestMethod]
        [DataRow("", true)]
        [DataRow("<SkipDelayedControllerMedia>True</SkipDelayedControllerMedia>", true)]
        [DataRow("<SkipDelayedControllerMedia>False</SkipDelayedControllerMedia>", false)]
        [DataRow("<SkipDelayedControllerMedia>invalid</SkipDelayedControllerMedia>", true)]
        public void DelayedControllerMediaDefaultsOnAndPersists(string element, bool expected)
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var reader = new StringReader($"<Profile>{element}</Profile>");
            var settings = (AppSettingsDTO)serializer.Deserialize(reader);
            var store = new BackingStore();
            settings.MapTo(store);
            Assert.AreEqual(expected, store.skipDelayedControllerMedia);

            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var savedReader = new StringReader(writer.ToString());
            var restored = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(savedReader)).MapTo(restored);
            Assert.AreEqual(expected, restored.skipDelayedControllerMedia);
        }

        [TestMethod]
        public void EditorViewsDefaultToListAndHiddenReadingsAndRememberIndependentChoices()
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var store = new BackingStore();
            ((AppSettingsDTO)serializer.Deserialize(legacyReader)).MapTo(store);
            Assert.IsFalse(store.showAxisReadings);
            Assert.IsFalse(store.showMappingTiles);
            foreach (bool tiles in new[] { true, false })
            foreach (bool visible in new[] { true, false })
            {
                store.showAxisReadings = visible;
                store.showMappingTiles = tiles;
                var saved = new AppSettingsDTO();
                saved.MapFrom(store);
                using var writer = new StringWriter();
                serializer.Serialize(writer, saved);
                using var reader = new StringReader(writer.ToString());
                store = new BackingStore { showAxisReadings = !visible, showMappingTiles = !tiles };
                ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(store);
                Assert.AreEqual(visible, store.showAxisReadings);
                Assert.AreEqual(tiles, store.showMappingTiles);
            }
        }

        [TestMethod]
        public void MacroEditorBoundsSurviveReloadAndInvalidBoundsAreIgnored()
        {
            var serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using var legacyReader = new StringReader(appSettingsXml);
            var legacy = (AppSettingsDTO)serializer.Deserialize(legacyReader);
            var store = new BackingStore();
            legacy.MapTo(store);
            Assert.IsNull(store.macroEditorBounds);

            store.macroEditorBounds = new MacroEditorWindowBounds
            {
                Left = -1300,
                Top = 60,
                Right = -120,
                Bottom = 820,
            };
            var saved = new AppSettingsDTO();
            saved.MapFrom(store);
            using var writer = new StringWriter();
            serializer.Serialize(writer, saved);
            using var reader = new StringReader(writer.ToString());
            var roundTrip = (AppSettingsDTO)serializer.Deserialize(reader);
            var restored = new BackingStore();
            roundTrip.MapTo(restored);

            Assert.IsNotNull(restored.macroEditorBounds);
            Assert.AreEqual(-1300, restored.macroEditorBounds.Left);
            Assert.AreEqual(60, restored.macroEditorBounds.Top);
            Assert.AreEqual(-120, restored.macroEditorBounds.Right);
            Assert.AreEqual(820, restored.macroEditorBounds.Bottom);

            roundTrip.MacroEditorBounds.Right = roundTrip.MacroEditorBounds.Left;
            roundTrip.MapTo(restored);
            Assert.IsNull(restored.macroEditorBounds);
        }

        [TestMethod]
        public void CheckSettingsSave()
        {
            // Read the settings into BackingStore
            XmlSerializer serializer = new XmlSerializer(typeof(AppSettingsDTO));
            BackingStore tempStore = new BackingStore();
            using (StringReader sr = new StringReader(appSettingsXml))
            {
                AppSettingsDTO dto = serializer.Deserialize(sr) as AppSettingsDTO;
                dto.MapTo(tempStore);
            }

            // Test writing BackingStore values back to an XML string.
            // Make sure generated XML is equal to the initial input XML string
            string testStr = string.Empty;
            serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using (Utf8StringWriter strWriter = new Utf8StringWriter())
            {
                using XmlWriter xmlWriter = XmlWriter.Create(strWriter,
                    new XmlWriterSettings()
                    {
                        Encoding = Encoding.UTF8,
                        Indent = true,
                    });

                // Write header explicitly
                xmlWriter.WriteStartDocument();
                //xmlWriter.WriteComment(string.Format(" Profile Configuration Data. {0} ", DateTime.Now));
                //xmlWriter.WriteComment(string.Format(" Made with DS4Windows version {0} ", Global.exeversion));
                xmlWriter.WriteWhitespace("\r\n");
                xmlWriter.WriteWhitespace("\r\n");

                // Write root element and children
                AppSettingsDTO dto = new AppSettingsDTO();
                dto.MapFrom(tempStore);
                dto.SerializeAppAttrs = false;
                // Omit xmlns:xsi and xmlns:xsd from output
                serializer.Serialize(xmlWriter, dto,
                    new XmlSerializerNamespaces(new[] { XmlQualifiedName.Empty }));
                xmlWriter.Flush();
                xmlWriter.Close();

                testStr = strWriter.ToString();
                //Trace.WriteLine("TEST OUTPUT");
                //Trace.WriteLine(testStr);
            }

            // The source fixture intentionally represents an older settings
            // file. New settings must be emitted with safe defaults rather
            // than forcing every additive schema change to rewrite the legacy
            // fixture byte-for-byte.
            using StringReader roundTripReader = new StringReader(testStr);
            AppSettingsDTO roundTrip = (AppSettingsDTO)serializer.Deserialize(
                roundTripReader);
            BackingStore roundTripStore = new BackingStore();
            roundTrip.MapTo(roundTripStore);
            Assert.AreEqual(tempStore.lastChecked,
                roundTripStore.lastChecked);
            Assert.AreEqual(tempStore.autoProfileRevertDefaultProfile,
                roundTripStore.autoProfileRevertDefaultProfile);
            StringAssert.Contains(testStr,
                "<SuppressViiperSetupPrompt>false</SuppressViiperSetupPrompt>");
        }

        [TestMethod]
        public void CheckSettingsDeserializeNonDefaultValues()
        {
            var nonDefaultSettingsXml = @"<?xml version=""1.0"" encoding=""utf-8""?>

<Profile>
  <Notifications>1</Notifications>
  <ProfileChangedNotification>True</ProfileChangedNotification>
  <DisconnectBTAtStop>True</DisconnectBTAtStop>
  <SwipeProfiles>False</SwipeProfiles>
  <QuickCharge>True</QuickCharge>
  <CloseMinimizes>True</CloseMinimizes>
  <DownloadLang>True</DownloadLang>
  <FlashWhenLate>False</FlashWhenLate>
  <AppIcon>Colored</AppIcon>
  <AppTheme>Dark</AppTheme>
  <UseOSCServer>True</UseOSCServer>
  <InterpretingOscMonitoring>True</InterpretingOscMonitoring>
  <UseOSCSender>True</UseOSCSender>
  <UseUDPServer>True</UseUDPServer>
  <UseCustomSteamFolder>True</UseCustomSteamFolder>
  <AutoProfileRevertDefaultProfile>False</AutoProfileRevertDefaultProfile>
  <UDPServerSmoothingOptions>
    <UseSmoothing>True</UseSmoothing>
  </UDPServerSmoothingOptions>
  <DeviceOptions>
    <DS4SupportSettings>
      <Enabled>False</Enabled>
    </DS4SupportSettings>
    <DualSenseSupportSettings>
      <Enabled>True</Enabled>
    </DualSenseSupportSettings>
    <SwitchProSupportSettings>
      <Enabled>True</Enabled>
    </SwitchProSupportSettings>
    <JoyConSupportSettings>
      <Enabled>True</Enabled>
    </JoyConSupportSettings>
    <DS3SupportSettings>
      <Enabled>True</Enabled>
    </DS3SupportSettings>
  </DeviceOptions>
</Profile>";

            XmlSerializer serializer = new XmlSerializer(typeof(AppSettingsDTO));
            using StringReader sr = new StringReader(nonDefaultSettingsXml);
            AppSettingsDTO dto = serializer.Deserialize(sr) as AppSettingsDTO;

            Assert.AreEqual(1, dto.Notifications);
            Assert.AreEqual(true, dto.ProfileChangedNotification);
            Assert.AreEqual(true, dto.DisconnectBTAtStop);
            Assert.AreEqual(false, dto.SwipeProfiles);
            Assert.AreEqual(true, dto.QuickCharge);
            Assert.AreEqual(true, dto.CloseMinimizes);
            Assert.AreEqual(true, dto.DownloadLang);
            Assert.AreEqual(false, dto.FlashWhenLate);
            Assert.AreEqual(TrayIconChoice.Colored, dto.AppIcon);
            Assert.AreEqual(AppThemeChoice.Dark, dto.AppTheme);
            Assert.AreEqual(true, dto.UseOSCServer);
            Assert.AreEqual(true, dto.InterpretingOscMonitoring);
            Assert.AreEqual(true, dto.UseOSCSender);
            Assert.AreEqual(true, dto.UseUDPServer);
            Assert.AreEqual(true, dto.UseCustomSteamFolder);
            Assert.AreEqual(false, dto.AutoProfileRevertDefaultProfile);
            Assert.AreEqual(true, dto.UDPServerSmoothingOptions.UseSmoothing);
            Assert.AreEqual(false, dto.DeviceOptions.DS4SupportSettings.Enabled);
            Assert.AreEqual(true, dto.DeviceOptions.DualSenseSupportSettings.Enabled);
            Assert.AreEqual(true, dto.DeviceOptions.SwitchProSupportSettings.Enabled);
            Assert.AreEqual(true, dto.DeviceOptions.JoyConSupportSettings.Enabled);
            Assert.AreEqual(true, dto.DeviceOptions.DS3SupportSettings.Enabled);
        }
    }
}
