# 0.3 · 12.5 · Куколка и бабочка

Проверки R05–R06 для T16–T18, T25–T27 и T30. Запуск из корня репозитория в PowerShell 7. Нужны .NET SDK 10, Python 3.11+, консольная Godot 4.8 .NET и Blender 5.3.1 со штатным NumPy. Задайте пути к двум исполняемым файлам в `$godot` и `$blender`. Закройте другие запуски игры для замера. Генерация, подключение к Hyper3D и личное сохранение для проверок не нужны.

## Подготовка и повторный вход

```powershell
dotnet build game/Pets.csproj
if ($LASTEXITCODE) { throw 'game' }
& $godot --headless --path game --import
if ($LASTEXITCODE) { throw 'import' }
python -B tests/stage49/test_runner.py
if ($LASTEXITCODE) { throw 'runner' }
dotnet build tests/Pets.Checks/Pets.Checks.csproj
if ($LASTEXITCODE) { throw 'checks' }
foreach ($group in '03-05','03-06','03-07','03-08') {
    dotnet tests/Pets.Checks/bin/Debug/net10.0/Pets.Checks.dll $group
    if ($LASTEXITCODE) { throw $group }
}
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python tests/flight/models.py
if ($LASTEXITCODE) { throw 'geometry' }
python -B tests/stage49/run.py --godot $godot visit03 emptyhearts03 fewhearts03 limit03 place03 portrait03 branch03 picture03 postpone03 shell03 dewcut03 starcut03 flight03 replay03 next03 tenflights03
```

[Драйвер](../stage49/README.md) создаёт отдельные каталоги `Pets-test-*` во временной папке и печатает путь каждого мира. Он сам запускает подготовительные сценарии и открывает тот же профиль повторно в пределах одного случая. Для чистого повтора выполните команду заново. Проверяйте код выхода 0, строки `OK` для всех запусков, `testN.log` и `consoleN.log` в указанном каталоге. При `FAIL`, исключении, ошибке загрузки, тайм-ауте или нехватке записей остановитесь и сохраните логи вне Git.

- В начале превращения гусеничка готова на 15-й день. Проверяются предварительный выбор и отмена, задержка записи решения, пауза и музыка, запрет перехода от случайного нажатия, ожидание касания куколки и затем бабочки. На обеих остановках отмена правой кнопкой сохраняет фазу. В режиме без окна каждое ожидание длится больше минуты игрового времени.
- `shell03`, `dewcut03`, `starcut03` выполняют по восемь запусков с прерыванием на границах эпизодов и внутри них. После загрузки сохраняются ветка, цвет, день и решение. `flight03` повторно входит в свободный полёт. Проверяются следование за курсором и посадка.
- `visit03` проводит Листочка через нижние маршруты гостей за 240 кадров. При расстоянии в плане меньше 1,45 м проверяется запас по высоте с учётом масштаба гостя. Приглашение с цветка должно вести к той же истории. `limit03`, `fewhearts03`, `emptyhearts03` проверяют размещение и приглашение при полном, неполном и пустом избранном. `next03` проверяет дарение, расстояние до яйца и повторный вход. `replay03` воспроизводит эпизоды в книге.
- `tenflights03` берёт исходное состояние «Девяти историй» из `buds9`. Сверяет восемь бабочек по номеру поколения и цвету крыльев до превращения десятой гусенички, при размещении украшения, посадке цветка, отмене у края и после портрета. Проверьте снимки `before`, `decor`, `plant` и `after`. На второй ветке памяти к этому моменту два цветка.

## Девять превращений с проверкой сеток

Для записи поз оставьте около 2 ГиБ под двоичные файлы и дополнительное место под кадры. Не трогайте окно игры. Порядок в команде соответствует трём окраскам для цветка, капли и звезды.

```powershell
$previous = $env:PETS_CHECK_WINGS
try {
    $env:PETS_CHECK_WINGS = '1'
    python -B tests/stage49/run.py --godot $godot --view flight03 mint03 amber03 dew03 dewmint03 dewamber03 star03 starmint03 staramber03
    if ($LASTEXITCODE) { throw 'flight' }
} finally {
    $env:PETS_CHECK_WINGS = $previous
}
# Set $dir to each printed scenario directory containing wings.bin.
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python tests/flight/check.py -- $dir
if ($LASTEXITCODE) { throw 'contacts' }
python -B tests/stage49/run.py --godot $godot --view visit03 emptyhearts03 fewhearts03 limit03 place03 next03 replay03 tenflights03
```

Запустите команду с `check.py` для **каждого из девяти** каталогов. [Wings.gd](Wings.gd) после отрисовки сохраняет треугольники в мировых координатах, включая текущую позу скелета. [check.py](check.py) проверяет по отдельности оба крыла, крепление к груди и отсутствие пересечения с лицом, а также контакты оболочки с героем. Ожидаются фазы 6–12, `collisions 0` и отсутствие ошибки крепления. Проверка выборочная. Она не оценивает вид бликов, прозрачность, движение между отсчётами и деформацию в шейдере.

Осмотрите PNG и повторите путь в игре без тестового ввода на отдельном мире. В `cradle-*` лапки опираются на лист, в `phase-7-*` спящего видно целиком. В `wait-8` и `phase-9-*` проверьте шов и раскрытие. В `wait-10`, `phase-11-*` и `landing` осмотрите обе щёчки и лапки. Сравните гостей до превращения и при посадке цветка, включая отмену, приглашение и возврат. Проверьте крылья у растущего яйца в `gift-*`, затем лицо, лист и раскрытие в воспоминании. Веточка меняет постановку, цвет берётся из истории.

Для сравнения нагрузки используйте одинаковые машину, разрешение, рендерер и сборку Debug. Запустите отдельно `python -B tests/stage49/run.py --godot $godot --view limit03`. В [DecorChecks.gd](../DecorChecks.gd) перед снимком `edit` после 36 кадров прогрева измеряются 60 интервалов между кадрами по монотонным часам при фиксированном игровом шаге 60 Гц. Строка `R06 window` содержит медиану, p95, максимум в мс и последние счётчики отрисовки. Это короткий замер одной сцены. Для сравнения с прежней версией нужен тот же блок замера и то же начальное размещение.

## Повторная подготовка из оригиналов

В репозитории есть редактируемые .blend и игровые GLB. Для воспроизведения обработки положите в отдельный каталог `$raw` исходные `chrysalis.glb` и `butterfly.glb` из [двух сохранённых заданий](../../docs/prototypes/0.3/resources.md#125--куколка-и-бабочка). Нужны ровно исходные байты, подготовка сверяет SHA-256 и отказывается перезаписывать результат. Используйте пустую подпапку `candidates` или дайте скрипту создать её.

```powershell
foreach ($name in 'chrysalis','butterfly') {
    & $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python art/blender/change/prepare.py -- $name $raw
    if ($LASTEXITCODE) { throw $name }
}
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python tests/flight/models.py -- (Join-Path $raw 'candidates')
```

В каждой из шести деталей ожидается `intersections 0`, у обеих створок совпадает контур из 336 вершин. Сверьте число треугольников с паспортом. Оригиналы, рабочие каталоги, снимки, записи поз и логи не добавляйте в Git.
