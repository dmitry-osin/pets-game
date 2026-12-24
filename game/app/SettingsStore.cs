using System;
using System.IO;
using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class SettingsStore
{
    private string? _path;
    internal event Action<SettingsData>? AudioChanged;
    private bool _dirty;
    private bool _unreadable;
    internal SettingsData Data { get; private set; } = new(AudioLevels.Defaults);
    internal string Notice { get; private set; } = "";

    internal void Load(string root, WorldSnapshot? profile)
    {
        _path = Path.Combine(root, "device.cfg");
        string? device = ReadOptional(_path);
        if (device != null)
        {
            if (SettingsData.TryDevice(device, out var saved)) Data = saved!;
            else BlockWrite();
        }

        // Import display and profile audio independently. A failed write never
        // changes the legacy file, and saved profile audio always wins.
        bool importDisplay = device == null && !_unreadable;
        if (importDisplay || profile == null)
        {
            string? old = ReadOptional(Path.Combine(root, "settings.cfg"));
            if (old != null && SettingsData.TryDecode(old, out var legacy))
            {
                if (importDisplay)
                {
                    Data = legacy!;
                    _dirty = true;
                    Save();
                }
                else Data = Data with { Audio = legacy!.Audio };
            }
        }
        if (profile != null) Data = Data with { Audio = profile.Audio };
        Apply();
    }

    private string? ReadOptional(string path)
    {
        try { return File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (path == _path) BlockWrite();
            else Notice = "Не удалось прочитать прежние настройки.";
            return null;
        }
    }

    private void BlockWrite()
    {
        _unreadable = true;
        Notice = "Настройки экрана недоступны. Изменения действуют до выхода.";
    }

    internal void BindEvents(LifeState? life)
    {
        Data=Data with { Events=life==null ? null : EventLevels.From(life) };
        Apply();
    }

    internal void SetAudio(AudioLevels levels,EventLevels? events)
    {
        if (levels == Data.Audio && events==Data.Events) return;
        Data = Data with { Audio = levels, Events=events };
        Apply();
        AudioChanged?.Invoke(Data);
    }

    internal void SetDisplay(DisplayChoice display, GraphicsOptions graphics)
    {
        if (Data.Display == display && Data.Graphics == graphics) return;
        Data = Data with { Display = display, Graphics = graphics };
        _dirty = true;
        Save();
    }

    private void Apply()
    {
        foreach (var channel in Enum.GetValues<Channel>()) Level(channel.ToString(),Data.Audio[channel]);
        if(Data.Events is {} events)
        {
            Level("Speech",events.Speech);
            Level("Music",events.Music);
        }
        static void Level(string name,Volume level)
        {
            int bus=AudioServer.GetBusIndex(name);
            // Child buses already feed Master. Applying its gain twice would square it.
            if (level.Percent > 0) AudioServer.SetBusVolumeLinear(bus, level.Percent / 100f);
            AudioServer.SetBusMute(bus, level.Gain == 0);
        }
    }

    internal bool Save()
    {
        if (_unreadable) return false;
        if (!_dirty || _path == null) return true;
        // A second running instance must never publish another writer's partial file.
        string temp = $"{_path}.{Guid.NewGuid():N}.tmp";
        bool created = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(System.Text.Encoding.UTF8.GetBytes(Data.EncodeDevice()));
                stream.Flush(true);
            }
            File.Move(temp, _path, true);
            _dirty = false;
            Notice = "";
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (created) DiscardTemporary(temp);
            Notice = "Не удалось сохранить настройки. Проверьте место и доступ к файлу.";
            return false;
        }
    }

    private static void DiscardTemporary(string temp)
    {
        try { File.Delete(temp); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("Could not remove temporary settings file.");
        }
    }
}
