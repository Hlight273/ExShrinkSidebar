using System.IO;
using System.Text.Json;
using ExShrinkSidebar.Script.Core.Event;
using ExShrinkSidebar.Script.Model;
using ExShrinkSidebar.Script.Utils;
using static ExShrinkSidebar.Script.Localization.UiTextCatalog;
using MessageBox = System.Windows.MessageBox;

namespace ExShrinkSidebar.Script.Core
{
    public sealed class ConfigManager
    {
        private static readonly Lazy<ConfigManager> _instance = new(() => new ConfigManager());
        private readonly string configPath = ResHelper.GetButtonConfigPath();
        private long _lastId;
        private bool _legacy;
        private bool _protected;
        private bool _existing;

        public static ConfigManager Instance => _instance.Value;
        public AppConfig Config { get; private set; } = new();

        /// <summary>先识别磁盘结构，避免将未知格式反序列化成空配置再写回。</summary>
        private ConfigManager()
        {
            try
            {
                var initial = new ConfigProfile { name = Get(ProfileDefault) };
                Config.profiles.Add(initial);
                Config.activeProfileId = initial.id;
                string json;
                try
                {
                    json = File.ReadAllText(configPath);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    initial.buttons.Add(new ButtonConfig { id = 1, name = Get("ExConfigType_Notepad"), configType = ExConfigType.Notepad });
                    _lastId = 1;
                    UpdateAndSave(Config);
                    return;
                }

                _existing = true;
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                int version = root.TryGetProperty("version", out var field) ? field.GetInt32() : 1;
                if (version == 1 && root.TryGetProperty("buttons", out var buttons) && !root.TryGetProperty("profiles", out _))
                {
                    initial.buttons = buttons.Deserialize<List<ButtonConfig>>() ?? [];
                    _legacy = true;
                }
                else if (version == 2 && root.TryGetProperty("profiles", out _) && !root.TryGetProperty("buttons", out _))
                {
                    Config = root.Deserialize<AppConfig>() ?? throw new JsonException();
                }
                else
                {
                    throw new JsonException();
                }
                NormalizeConfig(Config);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                _protected = true;
                Config = new AppConfig();
                NormalizeConfig(Config);
                MessageBox.Show(Get(ProfileProtected), Get(ConfigEditorTitle));
            }
        }

        /// <summary>提交独立快照。只有磁盘替换成功后才发布正式配置，旧动作仍持有原树。</summary>
        public bool UpdateAndSave(AppConfig draft, bool positionOnly = false, DockPlacement? placement = null)
        {
            if (_protected)
            {
                if (!positionOnly) MessageBox.Show(Get(ProfileProtected), Get(ConfigEditorTitle));
                return false;
            }

            var temp = configPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            AppConfig snapshot;
            try
            {
                // 拖动只提交正式树，编辑器则只提交草稿树，互相不覆盖各自拥有的状态。
                snapshot = CloneConfig(positionOnly ? Config : draft);
                snapshot.dockPlacement = positionOnly ? placement : DockState.PlacementRestored ? DockState.Model.placement : Config.dockPlacement;
                var dir = Path.GetDirectoryName(configPath)!;
                Directory.CreateDirectory(dir);
                var backup = Path.Combine(dir, "config.v1.bak");
                if (_legacy && !File.Exists(backup))
                {
                    // 备份也完整写入后再发布，不把中断的半份文件误当成可恢复备份。
                    File.Copy(configPath, temp);
                    File.Move(temp, backup);
                }
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, snapshot, new JsonSerializerOptions { WriteIndented = true });
                    stream.Flush(true);
                }
                if (_existing)
                    File.Replace(temp, configPath, null);
                else
                    File.Move(temp, configPath);
            }
            catch (Exception ex)
            {
                try { File.Delete(temp); }
                catch (Exception cleanup) { System.Diagnostics.Debug.WriteLine(cleanup); }
                if (!positionOnly) MessageBox.Show(Get(ProfileSaveFailed) + Environment.NewLine + ex.Message, Get(ConfigEditorTitle));
                else System.Diagnostics.Trace.TraceError(ex.ToString());
                return false;
            }

            Config = snapshot;
            if (DockState.PlacementRestored) DockState.MarkPlacementSaved(snapshot.dockPlacement);
            _legacy = false;
            // 初始化时单例尚未构造完毕，首次渲染由主窗口加载流程负责。
            if (!positionOnly && (_existing || _instance.IsValueCreated))
                EVENT.emit(EventIds.ON_CONFIG_SAVED, this, new ConfigSavedEventArg());
            _existing = true;
            return true;
        }

        /// <summary>所有方案和未保存副本共享单调递增的节点编号。</summary>
        public long ReserveNextId() => checked(++_lastId);

        /// <summary>会话与提交快照保留标识，仅重建非持久化引用。</summary>
        public AppConfig CloneConfig(AppConfig source)
        {
            var copy = JsonSerializer.Deserialize<AppConfig>(JsonSerializer.SerializeToUtf8Bytes(source))!;
            NormalizeConfig(copy);
            return copy;
        }

        /// <summary>方案复制与跨方案复制共用此入口，整棵子树获得新编号并脱离源父节点。</summary>
        public ButtonConfig CopyTree(ButtonConfig source)
        {
            var copy = JsonSerializer.Deserialize<ButtonConfig>(JsonSerializer.SerializeToUtf8Bytes(source))!;
            NormalizeNodes([copy], null, null);
            return copy;
        }

        /// <summary>先扫描全部树再修复冲突，避免占用后续尚未访问的合法编号。</summary>
        private void NormalizeConfig(AppConfig config)
        {
            if (config.dockPlacement is { } placement &&
                (string.IsNullOrWhiteSpace(placement.device) || !Enum.IsDefined(placement.edge) || !double.IsFinite(placement.offsetDip)))
                config.dockPlacement = null;
            else if (config.dockPlacement is { } valid)
                config.dockPlacement = valid with { offsetDip = Math.Max(0, valid.offsetDip), autoCenter = valid.autoCenter ?? false };
            config.profiles ??= [];
            if (config.profiles.Count == 0)
                config.profiles.Add(new ConfigProfile { name = Get(ProfileDefault) });

            var ids = new HashSet<Guid>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var nodes = new HashSet<long>();
            foreach (var profile in config.profiles)
            {
                if (profile.id == Guid.Empty || !ids.Add(profile.id))
                {
                    profile.id = Guid.NewGuid();
                    ids.Add(profile.id);
                }
                profile.name = UniqueName(string.IsNullOrWhiteSpace(profile.name) ? Get(ProfileNew) : profile.name.Trim(), names);
                names.Add(profile.name);
                profile.buttons ??= [];
                _lastId = Math.Max(_lastId, GetMaxId(profile.buttons));
            }
            if (!ids.Contains(config.activeProfileId))
                config.activeProfileId = config.profiles[0].id;
            foreach (var profile in config.profiles)
                NormalizeNodes(profile.buttons, null, nodes);
        }

        /// <summary>为自动命名保留副本及数字后缀的空间，避免截断代理对。</summary>
        public static string UniqueName(string stem, HashSet<string> names, string suffix = "")
        {
            for (int n = 1; ; n++)
            {
                var tail = n == 1 ? suffix : $"{suffix} {n}";
                var length = Math.Min(stem.Length, 32 - tail.Length);
                if (length > 0 && char.IsHighSurrogate(stem[length - 1])) length--;
                var candidate = stem[..length].TrimEnd() + tail;
                if (!names.Contains(candidate)) return candidate;
            }
        }

        /// <summary>无编号集合代表主动复制，否则保留首个合法编号并修复重复值。</summary>
        private void NormalizeNodes(List<ButtonConfig> nodes, ButtonConfig? parent, HashSet<long>? seen)
        {
            foreach (var node in nodes)
            {
                if (seen == null || node.id <= 0 || !seen.Add(node.id))
                    node.id = ReserveNextId();
                node.name ??= string.Empty;
                node.icon ??= string.Empty;
                node.arg ??= new ButtonConfigNodeArg();
                if (node.configType == ExConfigType.Execute && string.IsNullOrWhiteSpace(node.arg.path) && !string.IsNullOrWhiteSpace(node.arg.script))
                    node.arg.path = node.arg.script;
                node.logicChain ??= [];
                node.Parent = parent;
                node.IsExpanded = node.useChainLogic;
                NormalizeNodes(node.logicChain, node, seen);
            }
        }

        /// <summary>递归计入所有嵌套动作，避免只按根列表分配编号。</summary>
        private static long GetMaxId(List<ButtonConfig>? nodes)
        {
            long max = 0;
            if (nodes != null)
                foreach (var node in nodes)
                    max = Math.Max(max, Math.Max(node.id, GetMaxId(node.logicChain)));
            return max;
        }
    }
}
