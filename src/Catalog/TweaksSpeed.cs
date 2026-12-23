using System.Collections.Generic;
using System.Linq;
using Xyron.Core;

namespace Xyron.Catalog
{
    public static partial class Tweaks
    {
        private const Importance Must = Importance.Essential;
        private const Importance Opt = Importance.Optional;
        private const string New = "yeni";

        private static List<Tweak> _all;
        public static List<Tweak> All
        {
            get { return _all ?? (_all = Performance().Concat(Gaming()).Concat(PowerItems()).Concat(Look()).Concat(TaskbarItems()).Concat(ExplorerItems()).Concat(Privacy()).Concat(Input()).Concat(Network()).Concat(Updates()).Concat(ServiceItems()).Select(b => b.T).ToList()); }
        }

        private static IEnumerable<B> Performance()
        {
            const Category C = Category.Performance;

            yield return new B("perf.animations", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Pencere animasyonlarını kapat", "Turn off window animations", "Отключить анимацию окон")
                .What("Pencere büyütme, menü açılma ve görev çubuğu animasyonlarını kaldırır. Arayüz daha hızlı tepki veriyormuş gibi hissettirir.",
                      "Removes the animations for windows, menus and the taskbar, so the interface feels quicker.",
                      "Убирает анимацию окон, меню и панели задач, интерфейс ощущается быстрее.")
                .Side("Geçişler sert görünür. Oyun FPS'ini değiştirmez.", "Transitions look abrupt. Does not change game FPS.", "Переходы становятся резкими. На FPS в играх не влияет.")
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3)
                .Text(B.CU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0")
                .Dword(B.CU, B.Adv, "TaskbarAnimations", 0)
                .ClearBits(B.CU, @"Control Panel\Desktop", "UserPreferencesMask", "0E1E0000");

            yield return new B("perf.menudelay", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Menü gecikmesini kısalt", "Shorten the menu delay", "Сократить задержку меню")
                .What("Alt menülerin açılmadan önce beklediği süreyi 400 ms'den 50 ms'ye indirir.",
                      "Lowers the wait before submenus open from 400 ms to 50 ms.",
                      "Уменьшает ожидание перед открытием подменю с 400 до 50 мс.")
                .Side("Fare menünün üzerinden geçerken alt menüler hemen açılır.", "Submenus open immediately when the mouse passes over them.", "Подменю открываются сразу при наведении мыши.")
                .Text(B.CU, @"Control Panel\Desktop", "MenuShowDelay", "50");

            yield return new B("perf.bgapps", C, Opt, Restart.SignOut, "3 Setup/9, 6 Windows/22")
                .Title("Mağaza uygulamalarının arka planda çalışmasını engelle", "Stop Store apps running in the background", "Запретить фоновую работу приложений из Store")
                .What("Microsoft Store uygulamaları pencereleri kapalıyken çalışamaz. RAM ve pil tasarrufu sağlar.",
                      "Microsoft Store apps cannot run while their window is closed. Saves memory and battery.",
                      "Приложения Microsoft Store не работают при закрытом окне. Экономит память и заряд.")
                .Side("Posta, Alarm ve Telefon Bağlantısı gibi uygulamalar kapalıyken bildirim göndermez.", "Apps such as Mail, Alarms and Phone Link stop sending notifications while closed.", "Почта, Будильники, Связь с телефоном не присылают уведомления в закрытом виде.")
                .Os(15063).Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2);

            yield return new B("perf.startupdelay", C, Opt, Restart.SignOut, New)
                .Title("Başlangıç uygulamalarındaki beklemeyi kaldır", "Remove the startup app delay", "Убрать задержку автозапуска")
                .What("Windows, masaüstü geldikten sonra başlangıç uygulamalarını birkaç saniye bekletir. Bu bekleme kaldırılır.",
                      "Windows waits a few seconds after the desktop appears before it starts your startup apps. This removes the wait.",
                      "Windows несколько секунд ждёт после появления рабочего стола, прежде чем запускать программы. Ожидание убирается.")
                .Side("Yavaş disklerde masaüstü ilk saniyelerde daha ağır gelebilir.", "On slow drives the desktop can feel heavier for the first seconds.", "На медленных дисках первые секунды рабочий стол может тормозить.")
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0);

            yield return new B("perf.priority", C, Opt, Restart.Reboot, "6 Windows/22")
                .Title("İşlemci zamanını öndeki programa ver", "Favour the program in front", "Отдавать время процессора активной программе")
                .What("Win32PrioritySeparation değerini 0x26 yapar: öndeki pencere kısa ve öncelikli işlemci dilimleri alır.",
                      "Sets Win32PrioritySeparation to 0x26: the window in front gets short, prioritised CPU slices.",
                      "Устанавливает Win32PrioritySeparation = 0x26: активное окно получает короткие приоритетные кванты.")
                .Side("Fark genelde ölçülemeyecek kadar küçüktür; arka plan işleri biraz yavaşlayabilir.", "The difference is usually too small to measure; background work may slow down slightly.", "Разница обычно неизмеримо мала; фоновые задачи могут чуть замедлиться.")
                .Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26);

            yield return new B("perf.memcompression", C, Opt, Restart.Reboot, "3 Setup/2, 8 Advanced/6")
                .Title("Bellek sıkıştırmayı kapat", "Turn off memory compression", "Отключить сжатие памяти")
                .What("Windows dolan RAM'i sıkıştırarak yer açar. Kapatınca bu iş için işlemci harcanmaz. Sadece 32 GB ve üzeri RAM'de düşün.",
                      "Windows compresses memory to free space. Turning it off saves that CPU work. Consider it only with 32 GB of RAM or more.",
                      "Windows сжимает память, чтобы освободить место. Отключение экономит работу процессора. Имеет смысл только при 32 ГБ ОЗУ и более.")
                .Side("RAM dolarsa bilgisayar diske daha çok yazar ve belirgin yavaşlar.", "If memory fills up, the PC writes more to disk and slows down noticeably.", "При нехватке памяти ПК чаще пишет на диск и заметно замедляется.")
                .Risk().Add(s => new Atom[] { new MemoryAtom { P1 = "MemoryCompression", Target = "0" } });

            yield return new B("perf.pagecombining", C, Opt, Restart.Reboot, "8 Advanced/6")
                .Title("Bellek sayfası birleştirmeyi kapat", "Turn off page combining", "Отключить объединение страниц памяти")
                .What("Aynı içerikli bellek sayfalarını arayıp birleştiren arka plan taramasını kapatır.",
                      "Stops the background scan that looks for identical memory pages and merges them.",
                      "Отключает фоновый поиск и объединение одинаковых страниц памяти.")
                .Side("RAM kullanımı biraz artar.", "Memory use rises slightly.", "Немного растёт расход памяти.")
                .Add(s => new Atom[] { new MemoryAtom { P1 = "PageCombining", Target = "0" } });

            yield return new B("perf.edge", C, Opt, Restart.None, "3 Setup/10")
                .Title("Edge'in arka planda çalışmasını kapat", "Stop Edge running in the background", "Запретить Edge работать в фоне")
                .What("Edge kapatıldığında arka planda kalmaz ve Windows açılırken önceden yüklenmez. Güvenlik güncellemeleri çalışmaya devam eder.",
                      "Edge no longer stays in the background after closing and is not preloaded at startup. Its security updates keep working.",
                      "Edge не остаётся в фоне после закрытия и не загружается заранее. Обновления безопасности продолжают работать.")
                .Side("Edge ilk açılışta biraz daha yavaş başlar. Edge ayarlarında 'kuruluşunuz tarafından yönetiliyor' yazar.", "Edge starts a little slower the first time. Its settings show 'managed by your organization'.", "Первый запуск Edge чуть медленнее. В настройках появится «управляется организацией».")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0);

            yield return new B("perf.storagesense", C, Opt, Restart.None, "6 Windows/22")
                .Title("Depolama Algılayıcısı'nı aç", "Turn on Storage Sense", "Включить контроль памяти")
                .What("Disk azaldığında Windows geçici dosyaları kendisi temizler. Orijinal script bunu kapatıyordu, burada açılıyor.",
                      "Windows cleans temporary files by itself when space runs low. The original script turned this off; here it is turned on.",
                      "Windows сама удаляет временные файлы, когда заканчивается место. Исходный скрипт отключал это, здесь функция включается.")
                .Side("Windows ayarlarına göre eski Geri Dönüşüm Kutusu dosyaları da silinebilir.", "Depending on your Windows settings, old Recycle Bin files may be deleted too.", "В зависимости от настроек могут удаляться и старые файлы из Корзины.")
                .Os(15063).Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 1);

            yield return new B("perf.maps", C, Opt, Restart.None, "6 Windows/22")
                .Title("Çevrimdışı harita güncellemesini kapat", "Turn off offline map updates", "Отключить обновление офлайн-карт")
                .What("Haritalar uygulaması için arka planda yapılan indirmeleri durdurur.", "Stops background downloads for the Maps app.", "Останавливает фоновые загрузки для приложения «Карты».")
                .Side("İndirdiğin haritalar güncellenmez.", "Maps you downloaded are no longer updated.", "Загруженные карты не обновляются.")
                .Dword(B.LM, @"SYSTEM\Maps", "AutoUpdateEnabled", 0);

            yield return new B("perf.longpaths", C, Opt, Restart.Reboot, "6 Windows/22")
                .Title("Uzun dosya yollarına izin ver", "Allow long file paths", "Разрешить длинные пути к файлам")
                .What("260 karakterden uzun yolları destekler. Git, Node ve Python projelerinde 'yol çok uzun' hatasını önler.",
                      "Supports paths longer than 260 characters. Prevents 'path too long' errors in Git, Node and Python projects.",
                      "Поддержка путей длиннее 260 символов. Предотвращает ошибку «слишком длинный путь» в Git, Node и Python.")
                .Side("Eski programlar bu uzun yolları yine de açamayabilir.", "Older programs may still fail to open such paths.", "Старые программы всё равно могут не открыть такие пути.")
                .Os(14393).Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1);

            yield return new B("perf.bsod", C, Opt, Restart.Reboot, "6 Windows/22")
                .Title("Mavi ekranda teknik ayrıntı göster", "Show technical details on blue screens", "Показывать технические сведения на синем экране")
                .What("Çökme ekranına hata parametrelerini ekler. Arıza ararken işe yarar.", "Adds the error parameters to the crash screen. Helps with troubleshooting.", "Добавляет параметры ошибки на экран сбоя. Помогает при диагностике.")
                .NoSide().Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1);
        }

        private static IEnumerable<B> Gaming()
        {
            const Category C = Category.Gaming;
            const string Store = @"System\GameConfigStore";
            const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

            yield return new B("game.mode", C, Must, Restart.None, "6 Windows/10, 6 Windows/22")
                .Title("Oyun Modu açık", "Game Mode on", "Игровой режим включён")
                .What("Oyun öndeyken Windows arka plan işlerini azaltır ve oyuna öncelik verir.", "While a game is in front, Windows reduces background work and gives the game priority.", "Когда игра активна, Windows сокращает фоновую работу и отдаёт приоритет игре.")
                .Side("Aynı anda yayın veya video işleme yapıyorsan o program yavaşlayabilir.", "If you stream or encode video at the same time, that program can slow down.", "Если одновременно идёт стрим или кодирование видео, эта программа может замедлиться.")
                .Os(15063).Dword(B.CU, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, true);

            yield return new B("game.dvr", C, Must, Restart.SignOut, "6 Windows/19, 6 Windows/22")
                .Title("Arka planda oyun kaydını kapat", "Turn off background game recording", "Отключить фоновую запись игр")
                .What("Xbox Game Bar'ın oyunu sürekli kaydetmesini (Game DVR) kapatır. Ekran kartı ve disk yükünü azaltır.",
                      "Turns off the constant recording of games by Xbox Game Bar (Game DVR). Reduces GPU and disk load.",
                      "Отключает постоянную запись игр через Xbox Game Bar (Game DVR). Снижает нагрузку на видеокарту и диск.")
                .Side("Win+Alt+G ile son saniyeleri kaydetme çalışmaz. OBS, ShadowPlay ve ReLive etkilenmez.", "Win+Alt+G (record what happened) stops working. OBS, ShadowPlay and ReLive are not affected.", "Win+Alt+G перестаёт работать. OBS, ShadowPlay и ReLive не затрагиваются.")
                .Dword(B.CU, Store, "GameDVR_Enabled", 0)
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);

            yield return new B("game.padbutton", C, Opt, Restart.None, "6 Windows/19, 6 Windows/22")
                .Title("Kol tuşuyla Game Bar açılmasın", "Do not open Game Bar with the controller", "Не открывать Game Bar кнопкой геймпада")
                .What("Oyun kolundaki Xbox tuşu Game Bar'ı açmaz.", "The Xbox button on a controller no longer opens Game Bar.", "Кнопка Xbox на геймпаде больше не открывает Game Bar.")
                .Side("Game Bar yalnızca Win+G ile açılır.", "Game Bar opens only with Win+G.", "Game Bar открывается только через Win+G.")
                .Dword(B.CU, @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0)
                .Dword(B.CU, @"Software\Microsoft\GameBar", "GamepadNexusChordEnabled", 0);

            yield return new B("game.barlinks", C, Opt, Restart.None, "6 Windows/22")
                .Title("'ms-gamingoverlay' uyarısını sustur", "Silence the 'ms-gamingoverlay' prompt", "Убрать запрос «ms-gamingoverlay»")
                .What("Game Bar kurulu olmayan sistemlerde (örneğin LTSC) oyun açılınca çıkan 'bu bağlantıyı açmak için uygulama gerekiyor' penceresini engeller.",
                      "Prevents the 'you need an app to open this link' window that appears with games on systems without Game Bar, such as LTSC.",
                      "Убирает окно «нужно приложение для открытия ссылки», которое появляется в играх на системах без Game Bar (например, LTSC).")
                .Side("Bu ayar açıkken Game Bar kurulu olsa bile açılmaz.", "While this is on, Game Bar does not open even if it is installed.", "Пока параметр включён, Game Bar не откроется, даже если установлен.")
                .Add(s => new[] { "ms-gamebar", "ms-gamebarservices", "ms-gamingoverlay" }.SelectMany(p => new Atom[]
                {
                    B.RegOf(Hive.HKCU, @"Software\Classes\" + p, "", "S:URL:" + p),
                    B.RegOf(Hive.HKCU, @"Software\Classes\" + p, "URL Protocol", "S:"),
                    B.RegOf(Hive.HKCU, @"Software\Classes\" + p, "NoOpenWith", "S:"),
                    B.RegOf(Hive.HKCU, @"Software\Classes\" + p + @"\shell\open\command", "", @"E:%SystemRoot%\System32\systray.exe")
                }));

            yield return new B("game.hags", C, Opt, Restart.Reboot, "5 Graphics/13, 6 Windows/22")
                .Title("Donanım hızlandırmalı GPU zamanlaması (HAGS)", "Hardware-accelerated GPU scheduling (HAGS)", "Аппаратное планирование GPU (HAGS)")
                .What("Ekran kartı kendi iş sırasını yönetir. DLSS 3 kare üretimi için gereklidir, bazı oyunlarda gecikmeyi azaltır.",
                      "The graphics card manages its own work queue. Required for DLSS 3 frame generation and can lower latency in some games.",
                      "Видеокарта сама управляет очередью задач. Требуется для генерации кадров DLSS 3, в части игр снижает задержку.")
                .Side("Eski kartlarda veya sürücülerde takılma yapabilir. Sürücü desteklemiyorsa etkisi olmaz.", "Can cause stutter with old cards or drivers. Has no effect if the driver does not support it.", "На старых картах и драйверах возможны подтормаживания. Без поддержки драйвера не действует.")
                .Os(19041).Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2);

            yield return new B("game.windowed", C, Opt, Restart.None, "5 Graphics/13, 6 Windows/22, 8 Advanced/11")
                .Title("Pencereli oyunlar için iyileştirme", "Optimizations for windowed games", "Оптимизация для игр в окне")
                .What("DirectX 10/11 oyunlarını pencere modunda daha düşük gecikmeli sunum yöntemine geçirir.", "Moves windowed DirectX 10/11 games to a lower-latency presentation mode.", "Переводит игры DirectX 10/11 в окне на режим вывода с меньшей задержкой.")
                .Side("Bazı eski oyunlarda görüntü bozulabilir; o durumda geri al.", "A few old games may show glitches; undo it in that case.", "В некоторых старых играх возможны артефакты; тогда отмените.")
                .Os(22000).Token(B.CU, DxKey, "DirectXUserGlobalSettings", "SwapEffectUpgradeEnable", "1");

            yield return new B("game.vrr", C, Opt, Restart.None, "5 Graphics/13, 6 Windows/22")
                .Title("Değişken yenileme hızı desteği (VRR)", "Variable refresh rate support (VRR)", "Поддержка переменной частоты (VRR)")
                .What("G-SYNC/FreeSync'i kendisi desteklemeyen DirectX 11 oyunlarında da kullanılır yapar.", "Enables G-SYNC/FreeSync in DirectX 11 games that do not support it themselves.", "Включает G-SYNC/FreeSync в играх DirectX 11, которые сами его не поддерживают.")
                .Side("VRR destekleyen monitör gerekir. Bazı ekranlarda parlaklık titreyebilir.", "Needs a VRR monitor. Brightness can flicker on some screens.", "Нужен монитор с VRR. На некоторых экранах возможно мерцание яркости.")
                .Os(18362).Token(B.CU, DxKey, "DirectXUserGlobalSettings", "VRROptimizeEnable", "1");

            yield return new B("game.mpo", C, Opt, Restart.Reboot, "8 Advanced/11")
                .Title("Çoklu düzlem kaplamayı kapat (MPO)", "Turn off multiplane overlay (MPO)", "Отключить многоплоскостное наложение (MPO)")
                .What("Titreme, siyah ekran veya video oynarken takılma yaşıyorsan dene. Sorunun yoksa dokunma.",
                      "Try this if you see flicker, black screens or stutter while a video plays. Leave it alone if you have no problem.",
                      "Попробуйте при мерцании, чёрном экране или рывках во время видео. Если проблем нет, не трогайте.")
                .Side("Pencereli oyunlarda gecikme biraz artabilir. Yeni Windows 11 sürümlerinde etkisi olmayabilir.", "Latency can rise slightly in windowed games. May have no effect on recent Windows 11 versions.", "В оконных играх задержка может чуть вырасти. На новых версиях Windows 11 может не действовать.")
                .Risk().Dword(B.LM, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5);

            yield return new B("game.fse", C, Opt, Restart.None, "8 Advanced/12")
                .Title("Eski tam ekran modunu tercih et", "Prefer classic exclusive fullscreen", "Предпочитать классический полноэкранный режим")
                .What("'Tam ekran iyileştirmeleri' yerine eski özel tam ekran modunu ister. Bazı eski DirectX 9-11 oyunlarında gecikmeyi düşürür.",
                      "Asks for classic exclusive fullscreen instead of 'fullscreen optimizations'. Can lower latency in some old DirectX 9-11 games.",
                      "Запрашивает классический полноэкранный режим вместо «оптимизации во весь экран». Может снизить задержку в старых играх DirectX 9-11.")
                .Side("Alt+Tab yavaşlar. DirectX 12 oyunlarında etkisi yoktur.", "Alt+Tab gets slower. No effect in DirectX 12 games.", "Alt+Tab работает медленнее. На игры DirectX 12 не влияет.")
                .Dword(B.CU, Store, "GameDVR_DXGIHonorFSEWindowsCompatible", 1)
                .Dword(B.CU, Store, "GameDVR_FSEBehaviorMode", 2)
                .Dword(B.CU, Store, "GameDVR_FSEBehavior", 2)
                .Dword(B.CU, Store, "GameDVR_HonorUserFSEBehaviorMode", 1);

            yield return new B("game.flip", C, Opt, Restart.Reboot, "8 Advanced/13")
                .Title("Anında kare gösterimini zorla (deneysel)", "Force immediate frame flips (experimental)", "Принудительный немедленный вывод кадров (эксперимент)")
                .What("ForceFlipTrueImmediateMode değerini açar. Microsoft bunu belgelemiyor, kazanç garanti değil.", "Turns on ForceFlipTrueImmediateMode. Microsoft does not document it, and a gain is not guaranteed.", "Включает ForceFlipTrueImmediateMode. Microsoft это не документирует, выигрыш не гарантирован.")
                .Side("Ekran yırtılması artabilir.", "Screen tearing can increase.", "Может усилиться разрыв кадров.")
                .Risk().Os(22000).Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers\Scheduler", "ForceFlipTrueImmediateMode", 1);

            yield return new B("game.msi", C, Opt, Restart.Reboot, "5 Graphics/9")
                .Title("Ekran kartında MSI kesme modu", "MSI interrupt mode for the graphics card", "Режим прерываний MSI для видеокарты")
                .What("Ekran kartının mesaj tabanlı kesme kullanmasını sağlar. Yeni sürücüler bunu zaten açar; durum 'Uygulandı' ise işin yok.",
                      "Lets the graphics card use message-signalled interrupts. Recent drivers already do this; if the status says 'Applied' there is nothing to do.",
                      "Включает для видеокарты прерывания на основе сообщений. Новые драйверы делают это сами; если статус «Применено», ничего делать не нужно.")
                .Side("Çok eski kartlarda açılış sorunu çıkarabilir. Sürücü güncellemesi ayarı sıfırlayabilir.", "Very old cards may have boot problems. A driver update can reset it.", "На очень старых картах возможны проблемы с загрузкой. Обновление драйвера может сбросить параметр.")
                .Risk().Needs(Texts.NoDevice).Add(s => Dynamic.DisplayMsi(s));

            yield return new B("game.nvp0", C, Opt, Restart.Reboot, "5 Graphics/8")
                .Title("NVIDIA: ekran kartını hep tam hızda tut", "NVIDIA: keep the card at full clocks", "NVIDIA: держать карту на полной частоте")
                .What("Kartın boşta saat hızını düşürmesini engeller (P0). Hafif oyunlardaki hız dalgalanmasını azaltır.", "Prevents the card from lowering its clocks when idle (P0). Reduces clock swings in light games.", "Не даёт карте снижать частоты в простое (P0). Уменьшает скачки частоты в лёгких играх.")
                .Side("Kart boştayken de ısınır, fan sesi ve elektrik tüketimi artar. Dizüstünde önerilmez.", "The card runs hotter, louder and uses more power even when idle. Not recommended on laptops.", "Карта греется, шумит и потребляет больше даже в простое. Для ноутбуков не рекомендуется.")
                .Risk().Needs(Texts.NoNvidia).Add(s => Dynamic.AdapterDword(s, "10DE", "DisableDynamicPstate", 1));

            yield return new B("game.nvhdcp", C, Opt, Restart.Reboot, "5 Graphics/7")
                .Title("NVIDIA: HDCP'yi kapat", "NVIDIA: turn off HDCP", "NVIDIA: отключить HDCP")
                .What("Görüntü kopya koruması el sıkışmasını kapatır. Yalnızca yakalama kartı veya monitörle HDCP sorunu yaşıyorsan dene.",
                      "Turns off the video copy-protection handshake. Try it only if a capture card or monitor has HDCP trouble.",
                      "Отключает согласование защиты видео от копирования. Пробуйте, только если есть проблемы HDCP с картой захвата или монитором.")
                .Side("Netflix, Disney+ ve Blu-ray yüksek çözünürlükte oynamaz veya siyah ekran verir.", "Netflix, Disney+ and Blu-ray will not play in high resolution or show a black screen.", "Netflix, Disney+ и Blu-ray не будут работать в высоком разрешении или покажут чёрный экран.")
                .Risk().Needs(Texts.NoNvidia).Add(s => Dynamic.AdapterDword(s, "10DE", "RMHdcpKeyglobZero", 1));

            yield return new B("game.amdulps", C, Opt, Restart.Reboot, "5 Graphics/5, 8 Advanced/14")
                .Title("AMD: ULPS uyku modunu kapat", "AMD: turn off ULPS sleep", "AMD: отключить сон ULPS")
                .What("İkinci veya boşta kalan AMD kartın derin uykuya geçmesini engeller. Uykudan dönerken siyah ekran sorununa iyi gelebilir.",
                      "Keeps an idle or second AMD card out of deep sleep. Can help with black screens on wake.",
                      "Не даёт простаивающей или второй карте AMD уходить в глубокий сон. Может помочь при чёрном экране после пробуждения.")
                .Side("Boşta tüketim artar. HAGS açıkken önerilmez.", "Idle power use rises. Not recommended together with HAGS.", "Растёт потребление в простое. Не рекомендуется вместе с HAGS.")
                .Risk().Needs(Texts.NoAmd).Add(s => Dynamic.AdapterDword(s, "1002", "EnableUlps", 0));

            yield return new B("game.amdquiet", C, Opt, Restart.SignOut, "5 Graphics/5")
                .Title("AMD yazılımında reklam ve kısayolları kapat", "Quiet the AMD software", "Убрать рекламу и горячие клавиши в ПО AMD")
                .What("Adrenalin'in web içeriği, animasyon, bildirim ve oyun içi kısayollarını kapatır.", "Turns off web content, animations, toasts and in-game hotkeys in Adrenalin.", "Отключает веб-контент, анимацию, уведомления и горячие клавиши в Adrenalin.")
                .Side("Alt+R gibi AMD kısayolları çalışmaz.", "AMD hotkeys such as Alt+R stop working.", "Горячие клавиши AMD, например Alt+R, перестают работать.")
                .Needs(Texts.NoAmd).Add(s => !Dynamic.Adapters(s, "1002").Any() ? new Atom[0] : new Atom[]
                {
                    B.RegOf(Hive.HKCU, @"Software\AMD\CN", "AllowWebContent", "S:false"),
                    B.RegOf(Hive.HKCU, @"Software\AMD\CN", "AnimationEffect", "S:false"),
                    B.RegOf(Hive.HKCU, @"Software\AMD\CN", "CN_Hide_Toast_Notification", "S:true"),
                    B.RegOf(Hive.HKCU, @"Software\AMD\DVR", "HotkeysDisabled", "D:1")
                });

            yield return new B("game.timer", C, Opt, Restart.Reboot, "6 Windows/30")
                .Title("Zamanlayıcı isteklerini tüm sisteme uygula", "Apply timer requests to the whole system", "Применять запросы таймера ко всей системе")
                .What("Windows 11'de bir programın istediği yüksek zamanlayıcı hassasiyeti yalnızca o programı etkiler. Bu ayar eski davranışı geri getirir. Araçlar bölümündeki zamanlayıcı ile birlikte işe yarar.",
                      "On Windows 11 a program's high timer precision affects only that program. This brings back the old behaviour. Useful together with the timer in Tools.",
                      "В Windows 11 высокая точность таймера действует только для запросившей программы. Параметр возвращает старое поведение. Полезно вместе с таймером в разделе «Инструменты».")
                .Side("Pil ömrü kısalır. Tek başına hiçbir şey değiştirmez.", "Shortens battery life. Changes nothing on its own.", "Сокращает время работы от батареи. Сам по себе ничего не меняет.")
                .Os(22000).Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1);
        }

        private static IEnumerable<B> PowerItems()
        {
            const Category C = Category.Power;

            yield return new B("power.plan", C, Opt, Restart.None, "6 Windows/29")
                .Title("Xyron performans güç planı", "Xyron performance power plan", "План питания Xyron «Производительность»")
                .What("Nihai/Yüksek performans planının ayrı bir kopyasını oluşturup etkinleştirir. Diğer planların silinmez. Yalnızca prize takılıyken geçerli değerler değişir.",
                      "Creates and activates a separate copy of the Ultimate/High performance plan. Your other plans are not deleted. Only plugged-in values are changed.",
                      "Создаёт и включает отдельную копию плана «Максимальная/Высокая производительность». Остальные планы не удаляются. Меняются только значения при питании от сети.")
                .Side("Elektrik tüketimi ve ısı artar. Dell/Alienware yazılımı planı kendisi değiştirebilir.", "Uses more power and runs warmer. Dell/Alienware software may switch the plan by itself.", "Растут потребление и нагрев. ПО Dell/Alienware может само переключать план.")
                .Add(s => new Atom[] { new PlanAtom { Target = PlanAtom.Ours + "|1" } });

            yield return new B("power.faststartup", C, Opt, Restart.None, "6 Windows/29")
                .Title("Hızlı Başlatma'yı kapat", "Turn off Fast Startup", "Отключить быстрый запуск")
                .What("Bilgisayar kapanırken çekirdeği diske kaydetmez, her açılış temiz olur. Sürücü ve çift sistem sorunlarını azaltır.",
                      "The PC no longer saves the kernel to disk at shutdown, so every start is clean. Reduces driver and dual-boot problems.",
                      "ПК больше не сохраняет ядро на диск при выключении, каждый запуск чистый. Меньше проблем с драйверами и двойной загрузкой.")
                .Side("Açılış birkaç saniye uzayabilir.", "Startup can take a few seconds longer.", "Загрузка может длиться на несколько секунд дольше.")
                .Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0);

            yield return new B("power.hibernate", C, Opt, Restart.None, "6 Windows/29")
                .Title("Hazırda beklemeyi kapat", "Turn off hibernation", "Отключить гибернацию")
                .What("hiberfil.sys dosyasını kaldırır ve RAM boyutunun yaklaşık %40'ı kadar disk alanı açar.", "Removes hiberfil.sys and frees disk space of roughly 40% of your RAM size.", "Удаляет hiberfil.sys и освобождает место примерно в 40% объёма ОЗУ.")
                .Side("Hazırda bekletme ve Hızlı Başlatma çalışmaz. Dizüstünde pil biterse açık işler kaybolur.", "Hibernate and Fast Startup stop working. On a laptop, open work is lost if the battery runs out.", "Гибернация и быстрый запуск не работают. На ноутбуке при разряде батареи открытая работа теряется.")
                .Add(s => new Atom[] { new HibernateAtom { Target = "0" } });

            yield return new B("power.throttling", C, Opt, Restart.Reboot, "6 Windows/29")
                .Title("Güç kısıtlamasını kapat", "Turn off power throttling", "Отключить регулирование мощности")
                .What("Windows'un arka plandaki programları düşük hızda çalıştırmasını engeller.", "Stops Windows from running background programs at reduced speed.", "Не даёт Windows замедлять фоновые программы ради экономии.")
                .Side("Dizüstünde pil daha çabuk biter.", "Laptop battery drains faster.", "Батарея ноутбука разряжается быстрее.")
                .Os(16299).Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1);

            yield return new B("power.usbsuspend", C, Opt, Restart.None, "6 Windows/29")
                .Title("USB seçmeli askıya almayı kapat", "Turn off USB selective suspend", "Отключить временное отключение USB")
                .What("Prize takılıyken USB aygıtlar uykuya alınmaz. Kopan fare, klavye veya ses kartı sorunlarına iyi gelir. Etkin güç planına yazılır.",
                      "USB devices are not put to sleep while plugged in. Helps with mice, keyboards or audio devices that drop out. Written to the active power plan.",
                      "При питании от сети USB-устройства не засыпают. Помогает при отключениях мыши, клавиатуры, звуковой карты. Записывается в активный план.")
                .Side("Boşta tüketim çok az artar.", "Idle power use rises very slightly.", "Потребление в простое чуть выше.")
                .ActivePlanAc(PowerIds.Usb, PowerIds.UsbSuspend, 0);

            yield return new B("power.aspm", C, Opt, Restart.None, "6 Windows/29")
                .Title("PCI Express güç tasarrufunu kapat", "Turn off PCI Express power saving", "Отключить энергосбережение PCI Express")
                .What("Prize takılıyken ekran kartı ve NVMe bağlantısı uykuya geçmez. Mikro takılmaları azaltabilir.", "The graphics card and NVMe link do not sleep while plugged in. Can reduce micro-stutter.", "При питании от сети шина видеокарты и NVMe не засыпает. Может уменьшить микрозадержки.")
                .Side("Boşta tüketim ve ısı biraz artar.", "Idle power use and heat rise slightly.", "Немного растут потребление и нагрев в простое.")
                .ActivePlanAc(PowerIds.Pcie, PowerIds.Aspm, 0);

            yield return new B("power.corepark", C, Opt, Restart.None, "6 Windows/29")
                .Title("Çekirdek park etmeyi kapat", "Turn off core parking", "Отключить парковку ядер")
                .What("Prize takılıyken işlemci çekirdekleri uyutulmaz.", "CPU cores are not parked while plugged in.", "При питании от сети ядра процессора не паркуются.")
                .Side("Bazı AMD X3D ve hibrit Intel işlemcilerde oyun performansını düşürebilir; onlarda kullanma.", "Can lower game performance on some AMD X3D and hybrid Intel CPUs; do not use it there.", "На некоторых AMD X3D и гибридных Intel может снизить производительность в играх; там не используйте.")
                .Risk().ActivePlanAc(PowerIds.Cpu, PowerIds.CoreParkMin, 100);

            yield return new B("power.waketimers", C, Opt, Restart.None, "6 Windows/29")
                .Title("Uykudan kendi kendine uyanmasın", "Do not wake up by itself", "Не просыпаться самостоятельно")
                .What("Zamanlanmış görevlerin bilgisayarı prize takılıyken uykudan uyandırmasını kapatır.", "Stops scheduled tasks from waking the PC while it is plugged in.", "Запрещает запланированным задачам будить ПК при питании от сети.")
                .Side("Gece bakımı ve güncelleme, bilgisayar uyanık olduğunda yapılır.", "Nightly maintenance and updates run when the PC is awake instead.", "Обслуживание и обновления выполняются, когда ПК включён.")
                .ActivePlanAc(PowerIds.Sleep, PowerIds.WakeTimers, 0);

            yield return new B("power.unhide", C, Opt, Restart.None, "6 Windows/29")
                .Title("Gizli güç ayarlarını göster", "Show hidden power settings", "Показать скрытые параметры питания")
                .What("Denetim Masası'ndaki gelişmiş güç ayarlarına çekirdek park etme ve USB bağlantı seçeneklerini ekler. Değerleri değiştirmez.",
                      "Adds core parking and USB link options to the advanced power settings in Control Panel. Does not change any value.",
                      "Добавляет парковку ядер и параметры USB в дополнительные параметры питания. Значения не меняет.")
                .NoSide().Needs(Texts.NoPowerSetting).Add(s => new[]
                {
                    @"54533251-82be-4824-96c1-47b60b740d00\0cc5b647-c1df-4637-891a-dec35c318583",
                    @"54533251-82be-4824-96c1-47b60b740d00\ea062031-0e34-4ff1-9b6d-eb1059334028",
                    @"2a737441-1930-4402-8d77-b2bebba308a3\0853a681-27c8-4100-a2fd-82013e970683",
                    @"2a737441-1930-4402-8d77-b2bebba308a3\d4e98f31-5ffe-4ce1-be31-1b38b384c009"
                }.Select(k => @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\" + k)
                 .Where(k => s.Reg.KeyExists(Hive.HKLM, k))
                 .Select(k => (Atom)B.RegOf(Hive.HKLM, k, "Attributes", "D:2")));

            yield return new B("power.devices", C, Opt, Restart.Reboot, "6 Windows/25")
                .Title("USB ve HID aygıtların güç tasarrufunu kapat", "Turn off power saving for USB and HID devices", "Отключить энергосбережение USB и HID")
                .What("Fare, klavye ve hub sürücülerinin var olan güç tasarrufu değerlerini kapatır. Aygıtlarda olmayan kayıtları eklemez.",
                      "Turns off the power-saving values that mouse, keyboard and hub drivers already have. Does not add entries that a device does not use.",
                      "Отключает уже имеющиеся параметры энергосбережения драйверов мыши, клавиатуры и хабов. Лишних записей не создаёт.")
                .Side("Yeni takılan aygıtlar için tekrar uygulamak gerekir. Dizüstünde pil biraz kısalır.", "Apply again for newly connected devices. Slightly shorter laptop battery life.", "Для новых устройств нужно применить снова. На ноутбуке батарея садится чуть быстрее.")
                .Needs(Texts.NoDevice).Add(s => Dynamic.DeviceValues(s, new[] { "USB", "HID" }, new[] { "EnhancedPowerManagementEnabled", "SelectiveSuspendEnabled", "SelectiveSuspendOn", "IdleInWorkingState" }));

            yield return new B("power.devicewake", C, Opt, Restart.Reboot, "6 Windows/25")
                .Title("Fare ve klavye bilgisayarı uyandırmasın", "Mouse and keyboard do not wake the PC", "Мышь и клавиатура не будят ПК")
                .What("USB ve HID aygıtların bilgisayarı uykudan uyandırma iznini kaldırır.", "Removes the permission of USB and HID devices to wake the PC.", "Отбирает у USB- и HID-устройств право будить ПК.")
                .Side("Bilgisayarı uykudan güç tuşuyla uyandırman gerekir.", "You have to wake the PC with the power button.", "Будить ПК придётся кнопкой питания.")
                .Needs(Texts.NoDevice).Add(s => Dynamic.DeviceValues(s, new[] { "USB", "HID" }, new[] { "WaitWakeEnabled" }));

            yield return new B("power.writecache", C, Opt, Restart.Reboot, "6 Windows/28")
                .Title("Disk yazma önbelleği boşaltmayı kapat", "Turn off write-cache buffer flushing", "Отключить очистку буфера кэша записи")
                .What("Windows diske 'veriyi hemen kalıcı yaz' komutu göndermez. Çok yazma yapan işlerde hız kazandırır. Sadece UPS'li veya pilli bilgisayarda düşün.",
                      "Windows stops telling the drive to store data permanently right away. Speeds up write-heavy work. Consider it only with a UPS or battery.",
                      "Windows не требует от диска сразу сохранять данные. Ускоряет работу с большим числом записей. Только при наличии ИБП или батареи.")
                .Side("Elektrik kesilirse veya sistem çökerse dosyalar bozulabilir, veri kaybolabilir.", "A power cut or crash can corrupt files and lose data.", "При отключении питания или сбое файлы могут повредиться, данные — потеряться.")
                .Risk().Needs(Texts.NoDevice).Add(s => Dynamic.DiskPowerProtected(s));
        }
    }
}
