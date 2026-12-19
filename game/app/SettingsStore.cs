using System;
using System.IO;
using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class SettingsStore
{
    private readonly string _path = ProjectSettings.GlobalizePath("user://settings.cfg");
    private bool _dirty;
    private bool _unreadable;
    internal SettingsData Data { get; private set; } = new(AudioLevels.Defaults);
    internal string Notice { get; private set; } = "";

    internal void Load()
    {
        try
        {
            if (SettingsData.TryDecode(File.ReadAllText(_path), out var settings))
                Data = settings!;
            else
                BlockWrite();
        }
        catch (FileNotFoundException)
        {
            // First launch. Merely opening the menu must not create a file.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            BlockWrite();
        }
        Apply();
    }

    private void BlockWrite()
    {
        _unreadable = true;
        Notice = "Не удалось прочитать настройки. Изменения действуют до выхода.";
    }

    internal void SetAudio(AudioLevels levels)
    {
        if (levels == Data.Audio) return;
        Data = Data with { Audio = levels };
        _dirty = true;
        Apply();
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
        foreach (var channel in Enum.GetValues<Channel>())
        {
            int bus = AudioServer.GetBusIndex(channel.ToString());
            var level = Data.Audio[channel];
            // Child buses already feed Master. Applying its gain twice would square it.
            if (level.Percent > 0) AudioServer.SetBusVolumeLinear(bus, level.Percent / 100f);
            AudioServer.SetBusMute(bus, level.Gain == 0);
        }
    }

    internal bool Save()
    {
        if (_unreadable) return false;
        if (!_dirty) return true;
        // A second running instance must never publish another writer's partial file.
        string temp = $"{_path}.{Guid.NewGuid():N}.tmp";
        bool created = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(System.Text.Encoding.UTF8.GetBytes(Data.Encode()));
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
