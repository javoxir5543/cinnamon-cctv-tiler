<div align="center">

<img src="screenshots/icon.png" alt="Cinnamon CCTV Tiler" width="128" height="128">

# Cinnamon CCTV Tiler

**Простой графический интерфейс для раскладки окон в стиле CCTV на Linux Mint / Cinnamon.**

[English](README.md) | **Русский** | [O'zbekcha](README.uz.md)

Хватит вручную расставлять окна. Откройте камеры, терминалы или дашборды — и
они автоматически выстроятся в аккуратную сетку «главное окно + вспомогательные».

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Python 3](https://img.shields.io/badge/python-3.8%2B-blue.svg)](https://www.python.org/)
[![GTK 3](https://img.shields.io/badge/GTK-3.24-blue.svg)](https://www.gtk.org/)
[![Platform](https://img.shields.io/badge/platform-Linux%20Mint%20Cinnamon-orange.svg)](#требования)

</div>

---

## Скриншот

![Главное окно Cinnamon CCTV Tiler](screenshots/main-window.ru.png)

Единственное окно содержит четыре раздела, расположенных сверху вниз:

1. **Автоматическая раскладка** — переключатель с подписью и строкой состояния
   под ним («Включено — окна размещаются автоматически»: зелёная при включении,
   красная при выключении).
2. **Вписать в тайл** — переключатель, который уменьшает каждое размещённое окно
   целиком, чтобы оно полностью помещалось в свой тайл без обрезки.
3. **Раскладка (пресет)** — выпадающий список пресетов greenTile (включая
   встроенный **Equal grid**) и кнопка **Новый пресет…** для создания пресета
   прямо в приложении.
4. **Не размещать** — строка ввода (список способов сравнения, текстовое поле и
   кнопка **Добавить**) над списком существующих правил. Каждое правило
   показывает свой текст, ниже — способ сравнения, справа — кнопка удаления.

Внизу строка состояния сообщает результат последнего действия: зелёным при
успехе, красным при ошибке.

> **Хотите заменить скриншот?** Сделайте снимок окна и сохраните его как
> `screenshots/main-window.ru.png`:
>
> ```bash
> LANGUAGE=ru LANG=ru_RU.UTF-8 cinnamon-cctv-tiler
> ```
>
> `LANGUAGE` важнее `LANG`, поэтому задавайте обе переменные.
>
> Дополнительные снимки можно хранить рядом как `main-window.ru.png` и
> `main-window.uz.png`.

---

## Что делает программа

Cinnamon CCTV Tiler — это небольшая панель управления для расширения
[greenTile](https://github.com/carsteneu/greenTile). Всё делается из одного окна:

| Раздел | Назначение |
| --- | --- |
| **Автоматическая раскладка** (переключатель) | Включает или выключает расширение greenTile |
| **Вписать в тайл** (переключатель) | Уменьшает каждое окно целиком, чтобы оно помещалось в свой тайл |
| **Раскладка (пресет)** | Выбирает активный пресет или создаёт новый |
| **Не размещать** | Управляет списком исключений greenTile — добавление и удаление правил |

Изменения записываются прямо в файл настроек greenTile, поэтому вступают в силу
при следующей раскладке. **Перезапуск Cinnamon не нужен.**

Интерфейс автоматически подстраивается под язык системы
(английский, русский и узбекский уже включены).

### Пресеты

Выпадающий список **Раскладка (пресет)** показывает все пресеты greenTile.
Встроенный пресет **Equal grid** доступен всегда:

| Окон | Раскладка |
| --- | --- |
| 2 | 1 × 1 (два столбца) |
| 3 | 1 + 2 |
| 4 | 2 × 2 |
| 5 | 1 + 4 |
| 6 | 3 × 3 |
| 7 | 1 + 6 |
| 8 | 4 × 4 |
| 9 | 4 + 5 |

Чётные числа делят монитор на равные столбцы; нечётные оставляют один высокий
столбец рядом со стопками (минимальный размер окна Chrome 751 × 172 px
ограничивает, насколько сильно может растянуться одно окно, поэтому нечётные
раскладки используют реально доступное место).

**Новый пресет…** открывает небольшой диалог: имя и по одной строке на каждое
число окон (2–9), каждая заполнена высотами стопок через запятую (например
`1, 2` — один столбец во всю высоту рядом со столбцом из двух). Пресет
сохраняется в greenTile и сразу назначается текущему рабочему столу.

### Вписать в тайл

При включённом **Вписать в тайл** каждое размещённое окно раскладывается на всю
полезную область монитора, а затем целиком уменьшается и центрируется в своём
тайле. Заголовок и содержимое остаются полностью видимыми — ничего не
обрезается. Клики, перетаскивание и колесо мыши перенаправляются в окно с
правильными координатами, поэтому уменьшенное окно ведёт себя как обычное.

Для «Вписать в тайл» нужны небольшое сопутствующее расширение Cinnamon
**cctv-fit@local** (устанавливается через `install.sh`) и пакет `python3-xlib`
для моста ввода:

```bash
sudo apt install python3-xlib
```

Без `python3-xlib` переключатель всё равно работает, но клики внутри
уменьшенного тайла попадали бы не туда, поэтому установите его.

### Реальные окна в раскладке

Четыре окна веб-приложения провайдера в пресете Equal grid (2 × 2), снимок из
реальной сессии Cinnamon:

![Четыре реальных окна в сетке 2x2](screenshots/tiling-4-equal-grid.png)

Те же четыре окна с включённым **Вписать в тайл** — каждое окно сохраняет весь
свой кадр и содержимое, уменьшенное и центрированное в тайле:

![Четыре реальных окна с «Вписать в тайл»](screenshots/tiling-4-fit.png)

Шесть окон в пресете Equal grid (два столбца по три), также с включённым
режимом:

![Шесть реальных окон с «Вписать в тайл»](screenshots/tiling-6-fit.png)

---

## Требования

| Компонент | Версия | Примечания |
| --- | --- | --- |
| Linux Mint (или любой рабочий стол Cinnamon) | Cinnamon 5.6+ | Сессия X11 |
| Python | 3.8+ | Уже установлен в Mint |
| PyGObject (GTK 3) | 3.24+ | Уже установлен в Mint |
| [greenTile](https://github.com/carsteneu/greenTile) | 2.4+ | **Нужно установить заранее** |
| `python3-xlib` | любая | Только для переключателя **Вписать в тайл** |
| `gettext` | необязательно | Только для компиляции переводов |

Проверьте наличие Python и GTK:

```bash
python3 -c "import gi; gi.require_version('Gtk','3.0'); from gi.repository import Gtk; print('GTK OK')"
```

Если команда не сработала:

```bash
sudo apt install python3-gi gir1.2-gtk-3.0
```

### Сначала установите greenTile

greenTile отсутствует в магазине Cinnamon Spices. Установите его из официального
репозитория:

```bash
git clone https://github.com/carsteneu/greenTile.git
cd greenTile && bash install.sh
```

Затем перезапустите Cinnamon: нажмите <kbd>Alt</kbd>+<kbd>F2</kbd>, введите `r`,
нажмите <kbd>Enter</kbd>.

---

## Установка

```bash
bash install.sh
```

Это всё. Скрипт:

1. Проверяет наличие Python 3 и GTK 3
2. Копирует программу в `~/.local/share/cinnamon-cctv-tiler/`
3. Компилирует переводы (`po/*.po` → `locale/*/LC_MESSAGES/*.mo`)
4. Создаёт команду `cinnamon-cctv-tiler` в `~/.local/bin/`
5. Добавляет ярлык **CCTV Tiler** в меню приложений и на рабочий стол

**`sudo` не требуется** — всё остаётся в вашем домашнем каталоге.

### Запуск

- Нажмите значок **CCTV Tiler** на рабочем столе, или
- Найдите **CCTV Tiler** в меню приложений, или
- Выполните `cinnamon-cctv-tiler` в терминале

### Удаление

```bash
bash install.sh --uninstall
```

Удаляются программа, ярлык и значок. Ваши настройки в
`~/.config/cinnamon-cctv-tiler/` сохраняются — удалите эту папку, чтобы убрать и их.

---

## Использование

### Включение и выключение раскладки

Используйте переключатель **Автоматическая раскладка**. При выключении greenTile
убирается из списка включённых расширений Cinnamon; все остальные ваши
расширения остаются нетронутыми. При включении он возвращается.

### Выбор раскладки

Выберите пресет в списке **Раскладка (пресет)**. Раскладки выбираются
**автоматически** в зависимости от числа окон на экране — переключать их вручную
не нужно. Встроенный пресет `cctv_auto` покрывает от 2 до 9+ окон: одно главное
окно плюс сетка вспомогательных.

### Исключение приложений

Некоторые окна не должны участвовать в раскладке — музыкальный плеер, плавающий
калькулятор, видеозвонок. Добавьте их в раздел **Не размещать**. Доступны три
способа сравнения:

| Способ | Сравнивает | Пример |
| --- | --- | --- |
| **Класс окна** | Класс или instance окна, **точно** (без учёта регистра) | `firefox`, `nemo` |
| **Заголовок содержит** | Подстроку в любом месте заголовка окна | `Загрузка` |
| **Идентификатор приложения** | ID приложения или `StartupWMClass` | `firefox.desktop` |

> **Внимание:** *Класс окна* — это точное совпадение, а не подстрока. Добавив
> `nemo`, вы сопоставите класс `nemo`, но **не** `nemo-desktop` — его нужно
> добавить отдельно.

Как узнать класс окна:

```bash
xprop WM_CLASS      # затем щёлкните по окну
# или
wmctrl -lx
```

### Языки

Интерфейс следует стандартному порядку поиска локали:

```
LANGUAGE  →  LC_ALL  →  LC_MESSAGES  →  LANG
```

Если язык отсутствует или не поддерживается, используется английский, и
программа продолжает работать. Чтобы задать язык для одного запуска:

```bash
LANG=ru_RU.UTF-8 cinnamon-cctv-tiler
LANG=uz_UZ.UTF-8 cinnamon-cctv-tiler
```

Добавление нового языка:

```bash
cp po/cinnamon-cctv-tiler.pot po/de.po
# переведите значения msgstr в po/de.po
msgfmt --check -o locale/de/LC_MESSAGES/cinnamon-cctv-tiler.mo po/de.po
```

`install.sh` подхватывает все файлы `po/*.po` автоматически.

---

## Файлы конфигурации

| Путь | Содержимое |
| --- | --- |
| `~/.config/cinnamon-cctv-tiler/config.json` | Состояние интерфейса этой программы (последний пресет, вкл/выкл) |
| `~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json` | Собственные настройки greenTile — реальная конфигурация раскладки |

Cinnamon CCTV Tiler изменяет только ключи `exclusions` и `layouts` в файле
greenTile. Он записывает их атомарно и затем просит Cinnamon перечитать
настройки — так же, как это делает собственный диалог настроек greenTile, —
поэтому работающее расширение подхватывает изменения сразу, без перезапуска
Cinnamon.

---

## Сборка пакетов (необязательно)

### Debian / Ubuntu `.deb`

`.deb` — самый удобный вариант для пользователей Mint. Минимальный рабочий рецепт:

```
cinnamon-cctv-tiler_1.0.0_all/
├── DEBIAN/
│   ├── control
│   └── postinst
└── usr/
    ├── bin/cinnamon-cctv-tiler
    ├── share/cinnamon-cctv-tiler/{main.py,icon.png,locale/}
    └── share/applications/cinnamon-cctv-tiler.desktop
```

`DEBIAN/control`:

```
Package: cinnamon-cctv-tiler
Version: 1.0.0
Architecture: all
Depends: python3, python3-gi, gir1.2-gtk-3.0
Maintainer: javoxir5543 <javoxir5543@users.noreply.github.com>
Description: GUI for CCTV-style window tiling on Cinnamon
 A small control panel for the greenTile extension.
```

Затем:

```bash
dpkg-deb --build --root-owner-group cinnamon-cctv-tiler_1.0.0_all
sudo apt install ./cinnamon-cctv-tiler_1.0.0_all.deb
```

### AppImage

Соберите программу так, чтобы она запускалась без установки:

```bash
# 1. создаём структуру AppDir
mkdir -p AppDir/usr/bin AppDir/usr/share/cinnamon-cctv-tiler
cp main.py cinnamon-cctv-tiler.png AppDir/usr/share/cinnamon-cctv-tiler/
cp -r locale AppDir/usr/share/cinnamon-cctv-tiler/
printf '#!/bin/sh\nexec python3 "$APPDIR/usr/share/cinnamon-cctv-tiler/main.py" "$@"\n' \
  > AppDir/AppRun && chmod +x AppDir/AppRun

# 2. скачиваем appimagetool и собираем
wget -q https://github.com/AppImage/AppImageKit/releases/download/continuous/appimagetool-x86_64.AppImage
chmod +x appimagetool-x86_64.AppImage
./appimagetool-x86_64.AppImage AppDir Cinnamon_CCTV_Tiler-1.0.0-x86_64.AppImage
```

> AppImage **не** включает PyGObject/GTK надёжным образом — пользователю всё
> равно потребуется `python3-gi`. Для пользователей Mint обычно лучше `.deb`.

Оба результата уже учтены в `.gitignore`.

---

## Решение проблем

**«Настройки greenTile не найдены»**
Расширение не установлено. Проверьте:

```bash
ls ~/.local/share/cinnamon/extensions/greenTile@carsteneu
```

**Переключатель вкл/выкл ничего не делает**

```bash
gsettings get org.cinnamon enabled-extensions
```

при включённом переключателе должен содержать `greenTile@carsteneu`.

**Изменения не применяются сразу**
greenTile читает свои настройки при следующей раскладке. Откройте или закройте
окно либо заново запустите автоматическую раскладку сочетанием
<kbd>Super</kbd>+<kbd>Ctrl</kbd>+<kbd>a</kbd>.

**Значок на рабочем столе не запускается**
Cinnamon иногда помечает новые файлы `.desktop` как недоверенные. Щёлкните по
значку правой кнопкой и выберите **Разрешить запуск** (Allow Launching).

**«Вписать в тайл» неактивна или не работает**
Не установлено сопутствующее расширение. Установите его из репозитория:

```bash
bash install.sh          # заодно установит cctv-fit@local
```

и убедитесь, что есть `python3-xlib` (`sudo apt install python3-xlib`).

---

## Структура проекта

```
cinnamon-cctv-tiler/
├── main.py                    # приложение на GTK 3
├── install.sh                 # установка / удаление
├── fit-extension/             # сопутствующее расширение Cinnamon (вписать в тайл)
│   ├── extension.js
│   ├── fit-input.py           # мост ввода на Python-Xlib
│   └── metadata.json
├── cinnamon-cctv-tiler.png    # значок приложения (128×128)
├── po/                        # исходники переводов
│   ├── cinnamon-cctv-tiler.pot
│   ├── en.po
│   ├── ru.po
│   └── uz.po
├── locale/                    # скомпилированные переводы (.mo, генерируются)
├── screenshots/
├── tests/                     # набор тестов (обычный unittest)
├── LICENSE
├── .gitignore
├── CONTRIBUTING.md            # как внести вклад
├── README.md                  # английская версия
├── README.ru.md               # русская версия (этот файл)
└── README.uz.md               # узбекская версия
```

---

## Благодарности

Построено на [greenTile](https://github.com/carsteneu/greenTile) от carsteneu,
который в свою очередь является форком
[gTile](https://github.com/gTile/gTile) от shuairan.

## Участие в проекте

Проблемы, pull request'ы и переводы приветствуются — см.
[CONTRIBUTING.md](CONTRIBUTING.md).

## Лицензия

[MIT](LICENSE) © 2026 javoxir5543
