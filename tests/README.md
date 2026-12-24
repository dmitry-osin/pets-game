# Как повторить проверки «Домика Листочка»

Начните здесь после чистого клонирования или переустановки Windows. Вся подготовка выполняется из корня репозитория в PowerShell 7. Понадобятся Windows x64, Godot 4.8 stable **.NET** с консольным исполняемым файлом, SDK .NET 10 и CPython 3.11+. Python использует стандартную библиотеку. При первой сборке нужен доступ к пакетам NuGet. Для команд ниже достаточно командной строки, чаты и локальная настройка MCP не требуются.

| Что проверить | Где искать |
|---|---|
| Правила игры без движка | [Pets.Checks](Pets.Checks/Pets.Checks.csproj) |
| Сценарии в Godot, новые миры, повторный вход и копия выпуска | [Этап 49](stage49/README.md) |
| Ручная приёмка с отдельным постоянным миром | [Сборка и памятка для взрослого](stage49/manual.md) |
| Чистый Windows Release, часовой маршрут, режимы экрана и Windows Sandbox | [T39](t39/README.md) |
| Смысл T01–T39 и решения о приёмке | [Приёмка 0.2](../docs/prototypes/0.2/acceptance.md) и [протокол этапа 49](../docs/prototypes/0.2/2026-12-24-review.md) |

## Первый запуск

Сверьте версии. При ошибке остановитесь и сохраните вывод команды. Сначала соберите C#, затем импортируйте ресурсы в новом рабочем каталоге. При повторном запуске после изменений C# снова выполните сборку.

```powershell
$Godot = Read-Host 'Полный путь к Godot_v4.8-stable_mono_win64_console.exe'
git rev-parse HEAD
git status --short --branch
& $Godot --version
dotnet --list-sdks
python --version
dotnet build game/Pets.csproj
if ($LASTEXITCODE) { throw 'Build failed' }
& $Godot --headless --path game --import
if ($LASTEXITCODE) { throw 'Import failed' }
dotnet run --project tests/Pets.Checks/Pets.Checks.csproj -- all
if ($LASTEXITCODE) { throw 'C# checks failed' }
python -B tests/stage49/test_runner.py
if ($LASTEXITCODE) { throw 'Runner checks failed' }
python -B -m unittest discover -s tests/t39 -p "test_*.py"
if ($LASTEXITCODE) { throw 'T39 checks failed' }
python -B tests/stage49/run.py --godot $Godot intro49 share49
if ($LASTEXITCODE) { throw 'Godot checks failed' }
```

Последняя команда запускает знакомство с выходом и продолжением, затем проверяет общий запас яблок. Ожидаются строки `OK intro49 1/2`, `OK intro49 2/2` и `OK share49 1/1`. Процесс завершается с кодом 0. Проверка не требует окна. [Сравнение кадров и другие примеры](stage49/README.md) запускаются отдельно.

## Когда появляется новый сценарий

1. Сохраните исходники сценария и подготовки данных в `tests/`. Для повторяемых запусков через Godot добавьте имя в [каталог](stage49/cases.py). Не оставляйте единственную копию в чате или во временной папке.
2. Укажите версию, начальное состояние, число запусков, действия, ожидаемый результат и контрольный случай отмены или повторного входа. Приложите команду, признаки отказа и расположение журналов. Для замеров используйте [условия T39](t39/README.md).
3. Проверьте запуск без ранее созданных миров. Сохраните выводы с датой, версией сборки и ограничениями в протоколе. Сырые журналы, профили, скриншоты, шаблоны экспорта и исполняемые файлы остаются локально.
4. Проверьте видимость файлов через `git status --short --untracked-files=all`. При согласованном коммите включите сценарии вместе с инструкциями. Для восстановления с другого ПК нужна копия коммита вне этого компьютера.
