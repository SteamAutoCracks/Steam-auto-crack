using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using SteamAutoCrack.Core.Utils;
using static SteamAutoCrack.Core.Utils.SteamStubUnpackerConfig;

namespace SteamAutoCrack.Core.Config;

public class Config
{
    public delegate void LanguageChangedHandler(Languages newLanguage);

    /// <summary>
    ///     Program Language.
    /// </summary>
    public enum Languages
    {
        [Description("English")] en_US,
        [Description("简体中文")] zh_CN,
        [Description("繁體中文")] zh_TW,
        [Description("العربية")] ar,
        [Description("Български")] bg_BG,
        [Description("Čeština")] cs_CZ,
        [Description("Dansk")] da_DK,
        [Description("Nederlands")] nl_NL,
        [Description("Suomi")] fi_FI,
        [Description("Français")] fr_FR,
        [Description("Deutsch")] de_DE,
        [Description("Ελληνικά")] el_GR,
        [Description("Magyar")] hu_HU,
        [Description("Italiano")] it_IT,
        [Description("日本語")] ja_JP,
        [Description("한국어")] ko_KR,
        [Description("Norsk")] nb_NO,
        [Description("Polski")] pl_PL,
        [Description("Português")] pt_PT,
        [Description("Português (Brasil)")] pt_BR,
        [Description("Română")] ro_RO,
        [Description("Русский")] ru_RU,
        [Description("Español (España)")] es_ES,
        [Description("Español (Latinoamérica)")] es_419,
        [Description("Svenska")] sv_SE,
        [Description("ไทย")] th_TH,
        [Description("Türkçe")] tr_TR,
        [Description("Українська")] uk_UA,
        [Description("Tiếng Việt")] vi_VN
    }

    private static readonly ILogger _log = Log.ForContext<Config>();

    private static bool _SaveCrackConfig = CheckConfigFile();
    private static bool _EnableDebugLog;
    public static LoggingLevelSwitch loggingLevelSwitch = new();

    /// <summary>
    ///     Temp file path.
    /// </summary>
    public static string TempPath { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TEMP");

    /// <summary>
    ///     Config file path.
    /// </summary>
    public static string ConfigPath { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");

    /// <summary>
    ///     Steam emulator config path.
    /// </summary>
    public static string EMUConfigPath { get; set; } = Path.Combine(TempPath, "steam_settings");

    /// <summary>
    ///     Path of steam emulator files.
    /// </summary>
    public static string GoldbergPath { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Goldberg");

    /// <summary>
    ///     Path to process.
    /// </summary>
    public static string InputPath { get; set; } = string.Empty;

    /// <summary>
    ///     Goldberg emulator job ID.
    /// </summary>
    public static string GoldbergVersion { get; set; } = GetGoldbergVersion();

    /// <summary>
    ///     Enable Crack Applier Mode.
    /// </summary>
    public static bool CrackApplierMode { get; set; } = CheckCrackApplierMode();

    /// <summary>
    ///     Save Crack Process Config.
    /// </summary>
    public static bool SaveCrackConfig
    {
        get => CheckConfigFile();
        set
        {
            if (value)
                SaveConfig();
            else
                File.Delete(ConfigPath);
            _SaveCrackConfig = value;
        }
    }

    /// <summary>
    ///     Enable debug log.
    /// </summary>
    public static bool EnableDebugLog
    {
        get => _EnableDebugLog;
        set
        {
            _EnableDebugLog = value;
            if (value)
                loggingLevelSwitch.MinimumLevel = LogEventLevel.Debug;
            else
                loggingLevelSwitch.MinimumLevel = LogEventLevel.Information;
        }
    }

    /// <summary>
    ///     Program language.
    /// </summary>
    public static Languages Language
    {
        get => _language;
        set
        {
            if (_language != value)
            {
                _language = value;
                OnLanguageChanged?.Invoke(_language);
            }
        }
    }

    /// <summary>
    ///     Output log to file.
    /// </summary>
    public static bool LogToFile { get; set; }

    private static Languages _language { get; set; } = GetDefaultLanguage();

    public static EMUApplyConfigs EMUApplyConfigs { get; set; } = new();
    public static EMUConfigs EMUConfigs { get; set; } = new();
    public static SteamStubUnpackerConfigs SteamStubUnpackerConfigs { get; set; } = new();
    public static EMUGameInfoConfigs EMUGameInfoConfigs { get; set; } = new();
    public static GenCrackOnlyConfigs GenCrackOnlyConfigs { get; set; } = new();
    public static ProcessConfigs ProcessConfigs { get; set; } = new();

    /// <summary>
    ///     GitHub API Token for EMUUpdater.
    /// </summary>
    public static string GitHubToken { get; set; } = string.Empty;

    public static event LanguageChangedHandler? OnLanguageChanged;

    private static bool CheckConfigFile()
    {
        if (File.Exists(ConfigPath)) return true;
        return false;
    }

    public static void CheckInputPath()
    {
        if (!Directory.Exists(EMUConfigPath) && !File.Exists(EMUConfigPath)) throw new Exception("Invaild input path.");
    }

    public static string GetGoldbergVersion()
    {
        try
        {
            var versionFile = Path.Combine(GoldbergPath, "version");
            if (!File.Exists(versionFile))
            {
                versionFile = Path.Combine(GoldbergPath, "commit_id");
            }
            var ver = File.ReadLines(versionFile).FirstOrDefault();

            return string.IsNullOrWhiteSpace(ver) ? "N/A" : ver;
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Failed to get Goldberg Steam emulator version.");
            return "N/A";
        }
    }

    public static void ResettoDefaultAll()
    {
        EMUConfigPath = Path.Combine(TempPath, "steam_settings");
        GoldbergPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Goldberg");
        TempPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TEMP");
        EnableDebugLog = false;
        LogToFile = false;
        Language = GetDefaultLanguage();
        ResettoDefaultConfigs();
    }

    public static void ResettoDefaultConfigs()
    {
        EMUApplyConfigs.ResettoDefault();
        EMUConfigs.ResettoDefault();
        SteamStubUnpackerConfigs.ResettoDefault();
        EMUGameInfoConfigs.ResettoDefault();
        GenCrackOnlyConfigs.ResettoDefault();
        ProcessConfigs.ResettoDefault();
    }

    public static bool CheckCrackApplierMode()
    {
        if (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Apply_Crack"))) return true;
        return false;
    }

    public static void SaveConfig()
    {
        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            var jsonString = JsonSerializer.Serialize(new Configs
            {
                EMUApplyConfigs = EMUApplyConfigs,
                EMUConfigs = EMUConfigs,
                SteamStubUnpackerConfigs = SteamStubUnpackerConfigs,
                EMUGameInfoConfigs = EMUGameInfoConfigs,
                GenCrackOnlyConfigs = GenCrackOnlyConfigs,
                ProcessConfigs = ProcessConfigs,
                EnableDebugLog = EnableDebugLog,
                LogToFile = LogToFile,
                Language = Language
            }, options);
            File.WriteAllText(ConfigPath, jsonString);
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Error in saving config file.");
        }
    }

    public static bool LoadConfig()
    {
        try
        {
            var jsonString = File.ReadAllText(ConfigPath);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var configs = JsonSerializer.Deserialize<Configs>(jsonString, options);
            if (configs != null)
            {
                EMUApplyConfigs = configs.EMUApplyConfigs ?? EMUApplyConfigs;
                EMUConfigs = configs.EMUConfigs ?? EMUConfigs;
                SteamStubUnpackerConfigs = configs.SteamStubUnpackerConfigs ?? SteamStubUnpackerConfigs;
                EMUGameInfoConfigs = configs.EMUGameInfoConfigs ?? EMUGameInfoConfigs;
                GenCrackOnlyConfigs = configs.GenCrackOnlyConfigs ?? GenCrackOnlyConfigs;
                ProcessConfigs = configs.ProcessConfigs ?? ProcessConfigs;
                EnableDebugLog = configs.EnableDebugLog;
                LogToFile = configs.LogToFile;
                Language = configs.Language ?? GetDefaultLanguage();
                GitHubToken = !string.IsNullOrWhiteSpace(configs.GitHubToken) ? configs.GitHubToken.Trim() : string.Empty;
            }

            _log.Information("Config loaded.");
            return true;
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "Error in reading config file. Restoring to default value...");
            ResettoDefaultConfigs();
            return false;
        }
    }

    public static Languages GetDefaultLanguage()
    {
        var culture = CultureInfo.InstalledUICulture;
        var name = culture.Name;

        if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
            return Languages.zh_TW;

        if (name.Equals("pt-BR", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("pt-BR-", StringComparison.OrdinalIgnoreCase))
            return Languages.pt_BR;

        if (name.StartsWith("es-", StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("es-ES", StringComparison.OrdinalIgnoreCase))
            return Languages.es_419;

        return culture.TwoLetterISOLanguageName.ToLowerInvariant() switch
        {
            "ar" => Languages.ar,
            "bg" => Languages.bg_BG,
            "zh" => Languages.zh_CN,
            "cs" => Languages.cs_CZ,
            "da" => Languages.da_DK,
            "nl" => Languages.nl_NL,
            "fi" => Languages.fi_FI,
            "fr" => Languages.fr_FR,
            "de" => Languages.de_DE,
            "el" => Languages.el_GR,
            "hu" => Languages.hu_HU,
            "it" => Languages.it_IT,
            "ja" => Languages.ja_JP,
            "ko" => Languages.ko_KR,
            "nb" or "nn" or "no" => Languages.nb_NO,
            "pl" => Languages.pl_PL,
            "pt" => Languages.pt_PT,
            "ro" => Languages.ro_RO,
            "ru" => Languages.ru_RU,
            "es" => Languages.es_ES,
            "sv" => Languages.sv_SE,
            "th" => Languages.th_TH,
            "tr" => Languages.tr_TR,
            "uk" => Languages.uk_UA,
            "vi" => Languages.vi_VN,
            _ => Languages.en_US
        };
    }

    public static string GetLanguage() => GetLanguageCode(_language);

    public static string GetLanguageCode(Languages language) => language switch
    {
        Languages.en_US => "en-US",
        Languages.zh_CN => "zh-CN",
        Languages.zh_TW => "zh-TW",
        Languages.ar => "ar",
        Languages.bg_BG => "bg-BG",
        Languages.cs_CZ => "cs-CZ",
        Languages.da_DK => "da-DK",
        Languages.nl_NL => "nl-NL",
        Languages.fi_FI => "fi-FI",
        Languages.fr_FR => "fr-FR",
        Languages.de_DE => "de-DE",
        Languages.el_GR => "el-GR",
        Languages.hu_HU => "hu-HU",
        Languages.it_IT => "it-IT",
        Languages.ja_JP => "ja-JP",
        Languages.ko_KR => "ko-KR",
        Languages.nb_NO => "nb-NO",
        Languages.pl_PL => "pl-PL",
        Languages.pt_PT => "pt-PT",
        Languages.pt_BR => "pt-BR",
        Languages.ro_RO => "ro-RO",
        Languages.ru_RU => "ru-RU",
        Languages.es_ES => "es-ES",
        Languages.es_419 => "es-419",
        Languages.sv_SE => "sv-SE",
        Languages.th_TH => "th-TH",
        Languages.tr_TR => "tr-TR",
        Languages.uk_UA => "uk-UA",
        Languages.vi_VN => "vi-VN",
        _ => "en-US"
    };

    public static bool TryParseLanguage(string? value, out Languages language)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim();
            foreach (var candidate in Enum.GetValues<Languages>())
            {
                if (string.Equals(GetLanguageCode(candidate), trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidate.ToString(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    language = candidate;
                    return true;
                }
            }
        }

        language = default;
        return false;
    }
}

public sealed class NullableLanguageJsonConverter : JsonConverter<Config.Languages?>
{
    public override Config.Languages? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            return Config.TryParseLanguage(str, out var parsed) ? parsed : null;
        }

        // Ignore legacy numeric enum values and any invalid tokens so LoadConfig falls back to system language.
        reader.Skip();
        return null;
    }

    public override void Write(Utf8JsonWriter writer, Config.Languages? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
            writer.WriteStringValue(Config.GetLanguageCode(value.Value));
        else
            writer.WriteNullValue();
    }
}

public class Configs
{
    public EMUApplyConfigs? EMUApplyConfigs { get; set; }
    public EMUConfigs? EMUConfigs { get; set; }
    public SteamStubUnpackerConfigs? SteamStubUnpackerConfigs { get; set; }
    public EMUGameInfoConfigs? EMUGameInfoConfigs { get; set; }
    public GenCrackOnlyConfigs? GenCrackOnlyConfigs { get; set; }
    public ProcessConfigs? ProcessConfigs { get; set; }
    public bool EnableDebugLog { get; set; }
    public bool LogToFile { get; set; }
    [JsonConverter(typeof(NullableLanguageJsonConverter))]
    public Config.Languages? Language { get; set; }

    /// <summary>
    ///     GitHub API Token for EMUUpdater.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
    public string? GitHubToken { get; set; }
}

public class EMUApplyConfigs
{
    /// <summary>
    ///     Emulator save location.
    /// </summary>
    public string LocalSave { get; set; } = EMUApplyConfig.DefaultConfig.LocalSave;

    /// <summary>
    ///     Enable change default emulator save location.
    /// </summary>
    public bool UseLocalSave { get; set; } = EMUApplyConfig.DefaultConfig.UseLocalSave;

    /// <summary>
    ///     Use Experimental version of goldberg emulator.
    /// </summary>
    public bool UseGoldbergExperimental { get; set; } = EMUApplyConfig.DefaultConfig.UseGoldbergExperimental;

    /// <summary>
    ///     Detect file sign date and generate steam_interfaces.txt
    /// </summary>
    public bool GenerateInterfacesFile { get; set; } = EMUApplyConfig.DefaultConfig.GenerateInterfacesFile;

    /// <summary>
    ///     Force generate file steam_interfaces.txt (Ignore file sign date)
    /// </summary>
    public bool ForceGenerateInterfacesFiles { get; set; } = EMUApplyConfig.DefaultConfig.ForceGenerateInterfacesFiles;

    public void ResettoDefault()
    {
        LocalSave = EMUApplyConfig.DefaultConfig.LocalSave;
        UseLocalSave = EMUApplyConfig.DefaultConfig.UseLocalSave;
        UseGoldbergExperimental = EMUApplyConfig.DefaultConfig.UseGoldbergExperimental;
        GenerateInterfacesFile = EMUApplyConfig.DefaultConfig.GenerateInterfacesFile;
        ForceGenerateInterfacesFiles = EMUApplyConfig.DefaultConfig.ForceGenerateInterfacesFiles;
    }

    public EMUApplyConfig GetEMUApplyConfig()
    {
        return new EMUApplyConfig
        {
            ApplyPath = Config.InputPath,
            ConfigPath = Config.EMUConfigPath,
            GoldbergPath = Config.GoldbergPath,
            LocalSave = LocalSave,
            UseLocalSave = UseLocalSave,
            UseGoldbergExperimental = UseGoldbergExperimental,
            GenerateInterfacesFile = GenerateInterfacesFile,
            ForceGenerateInterfacesFiles = ForceGenerateInterfacesFiles
        };
    }
}

public class EMUConfigs
{
    /// <summary>
    ///     Set game language.
    /// </summary>
    public EMUConfig.Languages Language { get; set; } = EMUConfig.DefaultConfig.Language;

    /// <summary>
    ///     Set Steam ID.
    /// </summary>
    public string SteamID { get; set; } = EMUConfig.DefaultConfig.SteamID.ConvertToUInt64().ToString();

    /// <summary>
    ///     Set Steam account name.
    /// </summary>
    public string AccountName { get; set; } = EMUConfig.DefaultConfig.AccountName;

    /// <summary>
    ///     Set custom emulator listen port.
    /// </summary>
    public string ListenPort { get; set; } = EMUConfig.DefaultConfig.ListenPort.ToString();

    /// <summary>
    ///     Set Custom broadcast IP.
    /// </summary>
    public string CustomIP { get; set; } = EMUConfig.DefaultConfig.CustomIP;

    /// <summary>
    ///     Generate custom_broadcasts.txt
    /// </summary>
    public bool UseCustomIP { get; set; } = EMUConfig.DefaultConfig.UseCustomIP;

    /// <summary>
    ///     Encrypted Application Ticket.
    /// </summary>
    public string Ticket { get; set; } = EMUConfig.DefaultConfig.Ticket;

    /// <summary>
    ///     Disable all the networking functionality of the Steam emulator.
    /// </summary>
    public bool DisableNetworking { get; set; } = EMUConfig.DefaultConfig.DisableNetworking;

    /// <summary>
    ///     Emable Steam emulator offline mode.
    /// </summary>
    public bool Offline { get; set; } = EMUConfig.DefaultConfig.Offline;

    /// <summary>
    ///     Enable Steam emulator overlay.
    /// </summary>
    public bool EnableOverlay { get; set; } = EMUConfig.DefaultConfig.EnableOverlay;

    public void ResettoDefault()
    {
        Language = EMUConfig.DefaultConfig.Language;
        SteamID = EMUConfig.DefaultConfig.SteamID.ConvertToUInt64().ToString();
        AccountName = EMUConfig.DefaultConfig.AccountName;
        ListenPort = EMUConfig.DefaultConfig.ListenPort.ToString();
        CustomIP = EMUConfig.DefaultConfig.CustomIP;
        UseCustomIP = EMUConfig.DefaultConfig.UseCustomIP;
        Ticket = EMUConfig.DefaultConfig.Ticket;
        DisableNetworking = EMUConfig.DefaultConfig.DisableNetworking;
        Offline = EMUConfig.DefaultConfig.Offline;
        EnableOverlay = EMUConfig.DefaultConfig.EnableOverlay;
    }

    public EMUConfig GetEMUConfig()
    {
        var emuConfig = new EMUConfig
        {
            AccountName = AccountName,
            UseCustomIP = UseCustomIP,
            Ticket = Ticket,
            DisableNetworking = DisableNetworking,
            Offline = Offline,
            EnableOverlay = EnableOverlay,
            ConfigPath = Config.EMUConfigPath,
            Language = Language
        };
        emuConfig.SetSteamIDFromString(SteamID);
        emuConfig.SetListenPortFromString(ListenPort);
        emuConfig.SetCustomIPFromString(CustomIP);
        return emuConfig;
    }
}

public class SteamStubUnpackerConfigs
{
    /// <summary>
    ///     Keeps the .bind section in the unpacked file.
    /// </summary>
    public bool KeepBind { get; set; } = DefaultConfig.KeepBind;

    /// <summary>
    ///     Keeps the DOS stub in the unpacked file.
    /// </summary>
    public bool KeepStub { get; set; } = DefaultConfig.KeepStub;

    /// <summary>
    ///     Realigns the unpacked file sections.
    /// </summary>
    public bool Realign { get; set; } = DefaultConfig.Realign;

    /// <summary>
    ///     Recalculates the unpacked file checksum.
    /// </summary>
    public bool ReCalcChecksum { get; set; } = DefaultConfig.ReCalcChecksum;

    /// <summary>
    ///     SteamAPICheckBypass Mode
    /// </summary>
    public SteamAPICheckBypassModes SteamAPICheckBypassMode { get; set; } = DefaultConfig.SteamAPICheckBypassMode;

    /// <summary>
    ///     DLL hijacking name for SteamAPICheckBypass
    /// </summary>
    public SteamAPICheckBypassDLLs SteamAPICheckBypassDLL { get; set; } = DefaultConfig.SteamAPICheckBypassDLL;

    /// <summary>
    ///     SteamAPI Check Bypass Nth Time Setting
    /// </summary>
    public List<ulong> SteamAPICheckBypassNthTime { get; set; } = DefaultConfig.SteamAPICheckBypassNthTime;

    public void ResettoDefault()
    {
        KeepBind = DefaultConfig.KeepBind;
        KeepStub = DefaultConfig.KeepStub;
        Realign = DefaultConfig.Realign;
        ReCalcChecksum = DefaultConfig.ReCalcChecksum;
        SteamAPICheckBypassMode = DefaultConfig.SteamAPICheckBypassMode;
        SteamAPICheckBypassDLL = DefaultConfig.SteamAPICheckBypassDLL;
        SteamAPICheckBypassNthTime = DefaultConfig.SteamAPICheckBypassNthTime;
    }

    public SteamStubUnpackerConfig GetSteamStubUnpackerConfig()
    {
        return new SteamStubUnpackerConfig
        {
            KeepBind = KeepBind,
            KeepStub = KeepStub,
            Realign = Realign,
            ReCalcChecksum = ReCalcChecksum,
            SteamAPICheckBypassMode = SteamAPICheckBypassMode,
            SteamAPICheckBypassDLL = SteamAPICheckBypassDLL,
            SteamAPICheckBypassNthTime = SteamAPICheckBypassNthTime
        };
    }
}

public class EMUGameInfoConfigs
{
    public EMUGameInfoConfig.GeneratorGameInfoAPI GameInfoAPI { get; set; } =
        EMUGameInfoConfig.DefaultConfig.GameInfoAPI;

    public SteamWebAPIKeyType SteamWebAPIKeyType { get; set; } =
        EMUGameInfoConfig.DefaultConfig.SteamWebAPIKeyType;

    /// <summary>
    ///     Required when using Steam official Web API.
    /// </summary>
    public string SteamWebAPIKey { get; set; } = EMUGameInfoConfig.DefaultConfig.SteamWebAPIKey;

    /// <summary>
    ///     Enable generate game achievement images.
    /// </summary>
    public bool GenerateImages { get; set; } = EMUGameInfoConfig.DefaultConfig.GenerateImages;

    [JsonIgnore] public string AppID { get; set; } = string.Empty;

    /// <summary>
    ///     Use Steam Web App List when generating DLCs.
    /// </summary>
    public bool UseSteamWebAppList { get; set; } = EMUGameInfoConfig.DefaultConfig.UseSteamWebAppList;

    public void ResettoDefault()
    {
        SteamWebAPIKeyType = EMUGameInfoConfig.DefaultConfig.SteamWebAPIKeyType;
        SteamWebAPIKey = EMUGameInfoConfig.DefaultConfig.SteamWebAPIKey;
        GameInfoAPI = EMUGameInfoConfig.DefaultConfig.GameInfoAPI;
        GenerateImages = EMUGameInfoConfig.DefaultConfig.GenerateImages;
        UseSteamWebAppList = EMUGameInfoConfig.DefaultConfig.UseSteamWebAppList;
    }

    public EMUGameInfoConfig GetEMUGameInfoConfig()
    {
        var emuGameInfoConfig = new EMUGameInfoConfig
        {
            GameInfoAPI = GameInfoAPI,
            SteamWebAPIKeyType = SteamWebAPIKeyType,
            SteamWebAPIKey = SteamWebAPIKey,
            GenerateImages = GenerateImages,
            UseSteamWebAppList = UseSteamWebAppList,
            ConfigPath = Config.EMUConfigPath
        };
        emuGameInfoConfig.SetAppIDFromString(AppID);
        return emuGameInfoConfig;
    }
}

public class GenCrackOnlyConfigs
{
    /// <summary>
    ///     Crack only file output path.
    /// </summary>
    public string OutputPath { get; set; } = GenCrackOnlyConfig.DefaultConfig.OutputPath;

    /// <summary>
    ///     Create crack only readme file.
    /// </summary>
    public bool CreateReadme { get; set; } = GenCrackOnlyConfig.DefaultConfig.CreateReadme;

    /// <summary>
    ///     Pack Crack only file with .zip archive.
    /// </summary>
    public bool Pack { get; set; } = GenCrackOnlyConfig.DefaultConfig.Pack;

    public void ResettoDefault()
    {
        OutputPath = GenCrackOnlyConfig.DefaultConfig.OutputPath;
        CreateReadme = GenCrackOnlyConfig.DefaultConfig.CreateReadme;
        Pack = GenCrackOnlyConfig.DefaultConfig.Pack;
    }

    public GenCrackOnlyConfig GetGenCrackOnlyConfig()
    {
        return new GenCrackOnlyConfig
        {
            SourcePath = Config.InputPath,
            OutputPath = OutputPath,
            CreateReadme = CreateReadme,
            Pack = Pack
        };
    }
}

public class ProcessConfigs
{
    /// <summary>
    ///     Generate Steam emulator Game Info.
    /// </summary>
    public bool GenerateEMUGameInfo { get; set; } = true;

    /// <summary>
    ///     Generate Steam emulator config.
    /// </summary>
    public bool GenerateEMUConfig { get; set; } = true;

    /// <summary>
    ///     Unpack Steamstub.
    /// </summary>
    public bool Unpack { get; set; } = true;

    /// <summary>
    ///     Apply Steam emulator.
    /// </summary>
    public bool ApplyEMU { get; set; } = true;

    /// <summary>
    ///     Generate Crack Only Files.
    /// </summary>
    public bool GenerateCrackOnly { get; set; }

    /// <summary>
    ///     Restore Crack.
    /// </summary>
    public bool Restore { get; set; }

    public void ResettoDefault()
    {
        GenerateEMUGameInfo = true;
        GenerateEMUConfig = true;
        Unpack = true;
        ApplyEMU = true;
        GenerateCrackOnly = false;
        Restore = false;
    }
}