using System;
using Godot;
using Pets.Storage;

namespace Pets;

public partial class SaveNotice : CanvasLayer
{
    internal event Action? ActionPressed;
    private Control _board = null!;
    private Label _title = null!, _detail = null!;
    private Button _action = null!;

    public override void _Ready()
    {
        _board = GetNode<Control>("Board");
        _title = GetNode<Label>("Board/Title");
        _detail = GetNode<Label>("Board/Detail");
        _action = GetNode<Button>("Board/Action");
        _action.Pressed += Respond;
        GetViewport().SizeChanged += Fit;
        Fit();
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        _board.PivotOffset = _board.Size / 2;
        _board.Scale = Vector2.One * Mathf.Min(size.X / 940, size.Y / 740);
    }

    private void Respond() => ActionPressed?.Invoke();

    internal void WriteError() => Present("Не удалось сохранить игру",
        "Позовите взрослого. Проверьте свободное место и доступ к папке игры. Оставьте игру открытой и повторите сохранение.",
        "Повторить сохранение");

    internal void ReadError(LoadStatus status) => Present("Не удалось открыть мир", status switch
    {
        LoadStatus.Locked => "Игра уже открыта в другом окне. Закройте его и запустите игру снова.",
        LoadStatus.Unsupported => "Для этого сохранения нужна другая версия игры. Файлы остались без изменений.",
        LoadStatus.Denied => "Позовите взрослого. Проверьте доступ к папке сохранений и запустите игру снова.",
        _ => "Позовите взрослого. Не удалось прочитать мир и его копии. Все файлы остались на месте."
    }, "Выйти из игры");

    private void Present(string title, string detail, string action)
    {
        _title.Text = title;
        _detail.Text = detail;
        _action.Text = action;
        _action.Disabled = false;
        Show();
    }

    internal void Saving()
    {
        _action.Disabled = true;
        _action.Text = "Сохраняем…";
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
        _action.Pressed -= Respond;
    }
}
