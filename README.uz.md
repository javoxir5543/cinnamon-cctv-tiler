<div align="center">

<img src="screenshots/icon.png" alt="Cinnamon CCTV Tiler" width="128" height="128">

# Cinnamon CCTV Tiler

**Cinnamon o'rnatilgan Linux tizimlarida (Linux Mint, Ubuntu Cinnamon, Debian, Fedora, Arch…) CCTV uslubidagi oyna tartibi uchun oddiy GUI.**

[English](README.md) | [Русский](README.ru.md) | **O'zbekcha**

Oynalarni qo'lda surishdan charchadingizmi? Terminallaringizni yoki
dashboardlaringizni oching — ular avtomatik ravishda "bitta katta oyna +
kichiklari" ko'rinishidagi toza to'rga joylashadi.

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Python 3](https://img.shields.io/badge/python-3.8%2B-blue.svg)](https://www.python.org/)
[![GTK 3](https://img.shields.io/badge/GTK-3.24-blue.svg)](https://www.gtk.org/)
[![Platform](https://img.shields.io/badge/platform-Linux%20Cinnamon%206%2B-orange.svg)](#talablar)

</div>

---

## Skrinshot

![Cinnamon CCTV Tiler asosiy oynasi](screenshots/main-window.uz.png)

Bitta oyna to'rtta bo'limdan iborat (yuqoridan pastga):

1. **Kafelga sig'dirish** — asosiy funksiya, eng yuqorida: katta tugma, bir
   bosishda yoqiladi/o'chiriladi va holatini ko'rsatadi (YONIQ / O'CHIQ). Yoniq
   bo'lganda har bir oyna butunlay kichraytiriladi, shunda sarlavha satri bilan
   birga kafelga chetlaridan qirqilmasdan to'liq sig'adi.
2. **Avtomatik yopishtirish** — izohli tugma va uning ostida holat satri
   («Yoniq — oynalar avtomatik joylashtiriladi»: yoqilganda yashil, o'chirilganda
   qizil).
3. **Tartib (preset)** — greenTile'da saqlangan presetlar ro'yxati (jumladan
   o'rnatilgan **Equal grid**), **Yangi preset…** tugmasi va tanlangan preset
   nima qilishini oddiy tilda tushuntiruvchi satr — har bir oyna soni uchun
   bittadan, masalan «2 oyna → 1 + 1, 3 oyna → 1 + 2, …».
4. **Tegmaslik kerak** — kiritish satri (taqqoslash usuli ro'yxati, matn maydoni
   va **Qo'shish** tugmasi) va mavjud qoidalar ro'yxati. Har bir qoida o'z
   matnini, ostida taqqoslash usulini va o'ng tomonda o'chirish tugmasini
   ko'rsatadi.

Pastda holat satri oxirgi amal natijasini bildiradi: muvaffaqiyatda yashil,
xatoda qizil.

> **Skrinshotni almashtirmoqchimisiz?** Oynani suratga oling va
> `screenshots/main-window.uz.png` sifatida saqlang:
>
> ```bash
> LANGUAGE=uz LANG=uz_UZ.UTF-8 cinnamon-cctv-tiler
> ```
>
> `LANGUAGE` `LANG`dan ustun turadi, shuning uchun ikkalasini ham bering.
>
> Qo'shimcha suratlarni `main-window.ru.png` va `main-window.uz.png` nomlari
> bilan yonma-yon saqlash mumkin.

---

## Dastur nima qiladi

Cinnamon CCTV Tiler — [greenTile](https://github.com/carsteneu/greenTile)
kengaytmasi uchun kichik boshqaruv paneli. Hammasi bitta oynadan bajariladi:

| Bo'lim | Vazifasi |
| --- | --- |
| **Kafelga sig'dirish** (katta tugma) | Bir bosishda: har bir oyna butunlay kichrayib kafelga sig'adi |
| **Avtomatik yopishtirish** (tugma) | greenTile kengaytmasini yoqadi yoki o'chiradi |
| **Tartib (preset)** | Faol presetni tanlaydi, yangisini yaratadi va nima qilishini tushuntiradi |
| **Tegmaslik kerak** | greenTile istisnolar ro'yxatini boshqaradi — qoida qo'shish va o'chirish |

O'zgarishlar to'g'ridan-to'g'ri greenTile'ning o'z sozlamalar fayliga yoziladi,
shu sababli keyingi joylashtirishda kuchga kiradi. **Cinnamon'ni qayta ishga
tushirish shart emas.**

Interfeys tizim tiliga qarab avtomatik o'zgaradi
(ingliz, rus va o'zbek tillari tayyor holda keladi).

### Presetlar

**Tartib (preset)** ro'yxati greenTile'da saqlangan barcha presetlarni
ko'rsatadi, ostidagi satr esa tanlangan preset nima qilishini oddiy tilda
tushuntiradi — har bir oyna soni uchun bittadan. O'rnatilgan **Equal grid**
preseti doim mavjud:

| Oynalar | Tartib |
| --- | --- |
| 2 | 1 × 1 (ikki ustun) |
| 3 | 1 + 2 |
| 4 | 2 × 2 |
| 5 | 1 + 4 |
| 6 | 3 × 3 |
| 7 | 1 + 6 |
| 8 | 4 × 4 |
| 9 | 4 + 5 |

Juft sonlar monitorni teng ustunlarga bo'ladi; toq sonlar bitta baland ustunni
yig'ilgan ustunlar yoniga qo'yadi (Chrome oynasining eng kichik o'lchami
751 × 172 px bitta oynani qanchalik cho'zish mumkinligini cheklaydi, shuning
uchun toq tartiblar mavjud joydan foydalanadi).

**Yangi preset…** kichik oynani ochadi: nom va har bir oyna soni (2–9) uchun
bitta qator, har biri vergul bilan ajratilgan ustun balandliklari bilan
to'ldiriladi (masalan `1, 2` — to'liq balandlikdagi bitta ustun yonida ikkita
oynali ustun). Preset greenTile'ga saqlanadi va darhol joriy ish stoliga
tayinlanadi.

### Kafelga sig'dirish

Oynaning yuqorisidagi katta **Kafelga sig'dirish** tugmasi — dasturning asosiy
funksiyasi: bir bosishda yonadi, yana bir bosishda o'chadi, tugma va uning holat
satri doim haqiqiy holatni ko'rsatadi. Yoniq bo'lganda har bir joylashtirilgan
oyna monitorning to'liq foydali maydoniga joylanadi, so'ng butunlay
kichraytirilib kafelning o'rtasiga qo'yiladi. Sarlavha va mazmun to'liq
ko'rinadi — hech narsa qirqilmaydi. Kliklar, sudrab tashlash va sichqoncha
g'ildiragi oynaga to'g'ri koordinatalar bilan uzatiladi, shu sababli
kichraytirilgan oyna oddiy oyna kabi ishlaydi (bitta va ikki marta bosish,
sudrash va aylantirish ishlaydi).

Xuddi shu almashtirish Cinnamon panelida ham bor: `install.sh` qo'shadigan
**FIT ON / FIT OFF** tugmasi bir bosishda yoqadi yoki o'chiradi va doim
haqiqiy holatni ko'rsatadi.

Bundan tashqari «Kafelga sig'dirish»ni istalgan joyda
<kbd>Super</kbd>+<kbd>Alt</kbd>+<kbd>F</kbd> tugmalari bilan (`install.sh`
qo'shadi) yoki terminaldan almashtirish mumkin:

```bash
cinnamon-cctv-tiler --toggle-fit
```

Agar bu tugmalar band bo'lsa, uni Cinnamon'ning **Klaviatura → Qisqa yo'llar →
Maxsus qisqa yo'llar** bo'limida o'zgartiring.

Buning uchun kichik yordamchi Cinnamon kengaytmasi **cctv-fit@local**
(`install.sh` orqali o'rnatiladi) va kirish ko'prigi uchun `python3-xlib` paketi
kerak:

```bash
sudo apt install python3-xlib
```

`python3-xlib` bo'lmasa tugma ishlayveradi, lekin kichraytirilgan kafel ichidagi
kliklar noto'g'ri joyga tushardi, shuning uchun uni o'rnating.

### Haqiqiy oynalar tartibda

Teng 2 × 2 (Equal grid) presetida to'rtta provayder veb-ilova oynasi, haqiqiy
Cinnamon seansidan olingan surat:

![To'rtta haqiqiy oyna 2x2 teng to'rda](screenshots/tiling-4-equal-grid.png)

Xuddi shu to'rtta oyna **Kafel ichiga sig'dirish** yoniq holda — har bir oyna o'z
ramkasi va mazmunini saqlab, kafelda kichraytirilgan va markazlashtirilgan:

![To'rtta haqiqiy oyna «Kafel ichiga sig'dirish» bilan](screenshots/tiling-4-fit.png)

Equal grid presetida oltita oyna (ikki ustun, har birida uchta), yana yoniq
holda:

![Oltita haqiqiy oyna «Kafel ichiga sig'dirish» bilan](screenshots/tiling-6-fit.png)

---

## Windows 7–11 uchun port

Windows uchun WinForms'dagi mahalliy versiya [`windows/`](windows/README.md)
papkasida. U CCTV tartibining bir xil funksiyalarini — avtomatik joylashtirish,
**Kafelga sig'dirish** (ish stoli kompozitsiyasi mavjud bo'lsa DWM miniatyuralari
orqali jonli kichraytirilgan ko'rinish; oyna bilan ishlash uchun uning ko'rinishini
bosing; kompozitsiya mavjud bo'lmasa oddiy o'lcham o'zgartirish), presetlar va
**Tegmaslik kerak** istisnolar ro'yxati, bitta oynani
joylashtirish, sudrab boshqa kafelga tashlab joy almashtirish hamda
bildirishnomalar sohasidagi tugmalarni — Windows 7 (.NET Framework 4.x bilan),
8, 8.1, 10 va 11 uchun taqdim etadi. U Cinnamon va
greenTile'ga bog'liq emas va o'z sozlamalarini
`%APPDATA%\CCTV-Tiler\settings.json` faylida saqlaydi.

```bat
cd windows
install.bat
```

Tayyor `windows/dist/CctvTiler.exe` ham qo'shilgan; `build.bat` uni .NET
Framework'ning o'rnatilgan kompilyatori bilan qayta yig'adi (repo nusxasidan).
Tafsilotlar, cheklovlar va testlar [`windows/README.md`](windows/README.md) faylida.

---

## Talablar

| Komponent | Versiya | Izoh |
| --- | --- | --- |
| **Cinnamon** o'rnatilgan Linux distributivi (Linux Mint, Ubuntu Cinnamon, Debian, Fedora Cinnamon Spin, Arch/Manjaro, openSUSE) | Cinnamon 6.0+ | X11 seansi; GNOME, KDE, XFCE, MATE yoki Budgie emas |
| Python | 3.8+ | Mint'da o'rnatilgan yoki distributiv paketidan |
| PyGObject (GTK 3) | 3.24+ | Mint'da o'rnatilgan yoki distributiv paketidan |
| [greenTile](https://github.com/carsteneu/greenTile) | 2.4+ | **Avval o'rnatilishi kerak** |
| `python3-xlib` | har qanday | Faqat **Kafel ichiga sig'dirish** tugmasi uchun |
| `gettext` | ixtiyoriy | Faqat tarjimalarni kompilyatsiya qilish uchun |

**Sinovdan o'tkazilgan:** Linux Mint 22.3 Cinnamon (Cinnamon 6.6.9). Cinnamon
6.0+ va greenTile o'rnatilgan boshqa distributivlar ham ishlashi kerak: ilova
Cinnamon'ga xos qismlarga (`greenTile@carsteneu`, `org.cinnamon` GSettings va
`cctv-fit@local` kengaytma/applet) tayanadi, shuning uchun GNOME, KDE Plasma,
XFCE, MATE yoki Budgie'da ishlamaydi.

Python va GTK mavjudligini tekshiring:

```bash
python3 -c "import gi; gi.require_version('Gtk','3.0'); from gi.repository import Gtk; print('GTK OK')"
```

Agar xatolik bersa:

```bash
sudo apt install python3-gi gir1.2-gtk-3.0
```

Bu buyruq Debian/Ubuntu/Mint uchun; Fedora, Arch/Manjaro yoki openSUSE'da
PyGObject va GTK 3'ning mos paketlarini o'z paket menejeringiz bilan o'rnating.

### Avval greenTile'ni o'rnating

greenTile Cinnamon Spices do'konida yo'q. Uni rasmiy repozitoriydan o'rnating:

```bash
git clone https://github.com/carsteneu/greenTile.git
cd greenTile && bash install.sh
```

So'ng Cinnamon'ni qayta ishga tushiring: <kbd>Alt</kbd>+<kbd>F2</kbd> bosing,
`r` yozing va <kbd>Enter</kbd> bosing.

---

## O'rnatish

```bash
bash install.sh
```

Hammasi shu. Skript:

1. Python 3 va GTK 3 mavjudligini tekshiradi
2. Dasturni `~/.local/share/cinnamon-cctv-tiler/` ga ko'chiradi
3. Tarjimalarni kompilyatsiya qiladi (`po/*.po` → `locale/*/LC_MESSAGES/*.mo`)
4. `~/.local/bin/` papkasida `cinnamon-cctv-tiler` buyrug'ini yaratadi
5. Ilovalar menyusiga va ish stoliga **CCTV Tiler** yorlig'ini qo'shadi
6. Fit yordamchi kengaytmasi va paneldagi tugmani o'rnatadi hamda
   **Super+Alt+F** tugmalarini «Kafelga sig'dirish»ni yoqish/o'chirishga biriktiradi

**`sudo` talab qilinmaydi** — hamma narsa uy papkangizda qoladi.

### Ishga tushirish

- Ish stolidagi **CCTV Tiler** belgisini bosing, yoki
- Ilovalar menyusidan **CCTV Tiler** ni qidiring, yoki
- Terminalda `cinnamon-cctv-tiler` buyrug'ini yozing

### O'chirish

```bash
bash install.sh --uninstall
```

Dastur, yorliq va ikonka o'chiriladi. `~/.config/cinnamon-cctv-tiler/` dagi
shaxsiy sozlamalaringiz saqlanadi — ularni ham o'chirish uchun shu papkani
o'chiring.

---

## Foydalanish

### Yopishtirishni yoqish va o'chirish

**Avtomatik yopishtirish** tugmasidan foydalaning. O'chirsangiz, greenTile
Cinnamon'ning yoqilgan kengaytmalari ro'yxatidan chiqariladi; siz yoqqan boshqa
kengaytmalarga **hech qanday tegilmaydi**. Qayta yoqsangiz, u qaytadi.

### Tartibni tanlash

**Tartib (preset)** ro'yxatidan presetni tanlang. Tartiblar ekrandagi oyna soniga
qarab **avtomatik** tanlanadi — ularni qo'lda almashtirish shart emas. Tayyor
`cctv_auto` preseti 2 tadan 9+ tagacha oynani qamrab oladi: bitta katta oyna va
qolganlari uchun to'r.

### Ilovalarni istisno qilish

Ba'zi oynalar yopishtirilmasligi kerak — musiqa pleyeri, suzuvchi kalkulyator,
videoqo'ng'iroq. Ularni **Tegmaslik kerak** bo'limiga qo'shing. Uch xil
taqqoslash usuli mavjud:

| Usul | Nimani taqqoslaydi | Misol |
| --- | --- | --- |
| **Oyna klassi** | Oyna klassini yoki instance'ini, **aniq** (katta-kichik harf muhim emas) | `firefox`, `nemo` |
| **Sarlavhada** | Oyna sarlavhasining istalgan joyidagi matn bo'lagini | `Yuklanmoqda` |
| **Ilova ID** | Ilova ID si yoki `StartupWMClass` | `firefox.desktop` |

> **Eslatma:** *Oyna klassi* — bu **aniq tenglik**, matn bo'lagi emas. `nemo` ni
> qo'shsangiz, `nemo` klassiga mos keladi, lekin `nemo-desktop` ga **emas** — uni
> alohida qo'shishingiz kerak.

Oyna klassini bilish uchun:

```bash
xprop WM_CLASS      # so'ng oynani bosing
# yoki
wmctrl -lx
```

### Tillar

Interfeys standart til qidiruv tartibiga amal qiladi:

```
LANGUAGE  →  LC_ALL  →  LC_MESSAGES  →  LANG
```

Til topilmasa yoki qo'llab-quvvatlanmasa, ingliz tili ishlatiladi va dastur
ishlashda davom etadi. Bitta ishga tushirish uchun tilni majburlash:

```bash
LANG=ru_RU.UTF-8 cinnamon-cctv-tiler
LANG=uz_UZ.UTF-8 cinnamon-cctv-tiler
```

Yangi til qo'shish:

```bash
cp po/cinnamon-cctv-tiler.pot po/de.po
# po/de.po faylidagi msgstr qiymatlarini tarjima qiling
msgfmt --check -o locale/de/LC_MESSAGES/cinnamon-cctv-tiler.mo po/de.po
```

`install.sh` har bir `po/*.po` faylini avtomatik topadi.

---

## Sozlamalar fayllari

| Yo'l | Tarkibi |
| --- | --- |
| `~/.config/cinnamon-cctv-tiler/config.json` | Shu dasturning interfeys holati (oxirgi preset, yoqilgan/o'chirilgan) |
| `~/.config/cinnamon/spices/greenTile@carsteneu/greenTile@carsteneu.json` | greenTile'ning o'z sozlamalari — asosiy tartib konfiguratsiyasi |

Cinnamon CCTV Tiler greenTile faylidagi faqat `exclusions` va `layouts`
kalitlarini o'zgartiradi. U ularni atomik tarzda yozadi va keyin Cinnamon'dan
sozlamalarni qayta o'qishni so'raydi — greenTile'ning o'z sozlamalar oynasi
kabi — shuning uchun ishlab turgan kengaytma o'zgarishni darhol qabul qiladi,
Cinnamon'ni qayta ishga tushirish shart emas.

---

## Paket yig'ish (ixtiyoriy)

### Debian / Ubuntu `.deb`

`.deb` — Mint foydalanuvchilari uchun eng qulay variant. Eng kichik ishlaydigan
retsept:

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

So'ng:

```bash
dpkg-deb --build --root-owner-group cinnamon-cctv-tiler_1.0.0_all
sudo apt install ./cinnamon-cctv-tiler_1.0.0_all.deb
```

### AppImage

Dasturni o'rnatmasdan ishlaydigan qilib yig'ish:

```bash
# 1. AppDir tuzilmasini yaratish
mkdir -p AppDir/usr/bin AppDir/usr/share/cinnamon-cctv-tiler
cp main.py cinnamon-cctv-tiler.png AppDir/usr/share/cinnamon-cctv-tiler/
cp -r locale AppDir/usr/share/cinnamon-cctv-tiler/
printf '#!/bin/sh\nexec python3 "$APPDIR/usr/share/cinnamon-cctv-tiler/main.py" "$@"\n' \
  > AppDir/AppRun && chmod +x AppDir/AppRun

# 2. appimagetool yuklab olish va yig'ish
wget -q https://github.com/AppImage/AppImageKit/releases/download/continuous/appimagetool-x86_64.AppImage
chmod +x appimagetool-x86_64.AppImage
./appimagetool-x86_64.AppImage AppDir Cinnamon_CCTV_Tiler-1.0.0-x86_64.AppImage
```

> AppImage PyGObject/GTK ni ishonchli tarzda jamlamaydi — foydalanuvchiga baribir
> `python3-gi` kerak bo'ladi. Mint foydalanuvchilari uchun odatda `.deb` afzal.

Ikkala natija ham `.gitignore` da hisobga olingan.

---

## Muammolarni hal qilish

**«greenTile sozlamalari topilmadi»**
Kengaytma o'rnatilmagan. Tekshiring:

```bash
ls ~/.local/share/cinnamon/extensions/greenTile@carsteneu
```

**Yoqish/o'chirish tugmasi ishlamayapti**

```bash
gsettings get org.cinnamon enabled-extensions
```

tugma yoqilganda `greenTile@carsteneu` ni ko'rsatishi kerak.

**O'zgarishlar darhol qo'llanmayapti**
greenTile sozlamalarini keyingi joylashtirishda o'qiydi. Oyna oching yoki yoping,
yoxud <kbd>Super</kbd>+<kbd>Ctrl</kbd>+<kbd>a</kbd> bilan avtomatik joylashtirishni
qayta ishga tushiring.

**Ish stolidagi belgi ishga tushmayapti**
Cinnamon ba'zan yangi `.desktop` fayllarni ishonchsiz deb belgilaydi. Belgini
o'ng tugma bilan bosing va **Allow Launching** (Ishga tushirishga ruxsat) ni
tanlang.

**«Kafel ichiga sig'dirish» o'chirilgan yoki ishlamayapti**
Yordamchi kengaytma o'rnatilmagan. Uni repozitoriydan o'rnating:

```bash
bash install.sh          # cctv-fit@local ni ham o'rnatadi
```

va `python3-xlib` mavjudligiga ishonch hosil qiling (`sudo apt install python3-xlib`).

---

## Loyiha tuzilmasi

```
cinnamon-cctv-tiler/
├── main.py                    # GTK 3 dasturi
├── install.sh                 # o'rnatish / o'chirish
├── fit-extension/             # yordamchi Cinnamon kengaytmasi (kafelga sig'dirish)
│   ├── extension.js
│   ├── fit-input.py           # Python-Xlib kirish ko'prigi
│   └── metadata.json
├── cinnamon-cctv-tiler.png    # dastur ikonkasi (128×128)
├── po/                        # tarjima manbalari
│   ├── cinnamon-cctv-tiler.pot
│   ├── en.po
│   ├── ru.po
│   └── uz.po
├── locale/                    # kompilyatsiya qilingan tarjimalar (.mo, generatsiya)
├── screenshots/
├── tests/                     # testlar to'plami (oddiy unittest)
├── windows/                   # Windows 7–11 uchun mahalliy port (WinForms)
├── LICENSE
├── .gitignore
├── CONTRIBUTING.md            # hissa qo'shish qo'llanmasi
├── README.md                  # inglizcha versiya
├── README.ru.md               # ruscha versiya
└── README.uz.md               # o'zbekcha versiya (shu fayl)
```

---

## Minnatdorchilik

[greenTile](https://github.com/carsteneu/greenTile) asosida qurilgan (muallif
carsteneu), u o'z navbatida shuairan'ning
[gTile](https://github.com/gTile/gTile) loyihasining forki hisoblanadi.

## Hissa qo'shish

Muammolar, pull request'lar va tarjimalar mamnuniyat bilan qabul qilinadi —
[CONTRIBUTING.md](CONTRIBUTING.md) ga qarang.

## Litsenziya

[MIT](LICENSE) © 2026 javoxir5543
