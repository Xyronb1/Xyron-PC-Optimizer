using System.Collections.Generic;
using Xyron.Core;

namespace Xyron.Modules
{
    public enum ToolKind { Web, Settings, Program, User, Internal }

    public sealed class ToolItem
    {
        public string Id;
        public ToolKind Kind;
        public Tri Title, What;
        public string Target, Args;
        public bool Confirm;
        public string Source = "";
    }

    public sealed class ToolGroup { public Tri Title; public List<ToolItem> Items = new List<ToolItem>(); }

    /// <summary>Shortcuts and official download pages. Nothing is downloaded by the app; pages open in the browser after a click.</summary>
    public static class Tools
    {
        private static ToolItem Web(string id, string title, string url, string src, string tr, string en, string ru)
        {
            return new ToolItem { Id = id, Kind = ToolKind.Web, Title = new Tri(title, title, title), Target = url, Source = src, What = new Tri(tr, en, ru) };
        }

        private static ToolItem App(string id, string title, string url)
        {
            return Web(id, title, url, "4 Installers/1", "Resmi indirme sayfası", "Official download page", "Официальная страница загрузки");
        }

        private static ToolItem Set(string id, Tri title, string uri, string src, Tri what)
        {
            return new ToolItem { Id = id, Kind = ToolKind.Settings, Title = title, Target = uri, Source = src, What = what };
        }

        private static ToolItem Exe(string id, Tri title, string exe, string args, string src, Tri what, bool confirm = false)
        {
            return new ToolItem { Id = id, Kind = ToolKind.Program, Title = title, Target = exe, Args = args, Source = src, What = what, Confirm = confirm };
        }

        /// <summary>Windows program that opens with normal user rights, not as administrator.</summary>
        private static ToolItem User(string id, Tri title, string exe, Tri what) { return new ToolItem { Id = id, Kind = ToolKind.User, Title = title, Target = exe, Source = "yeni", What = what }; }

        private static ToolItem Inner(string id, Tri title, string src, Tri what) { return new ToolItem { Id = id, Kind = ToolKind.Internal, Title = title, Source = src, What = what }; }

        public static List<ToolGroup> All()
        {
            return new List<ToolGroup>
            {
                new ToolGroup { Title = new Tri("Güvenlik ve lisans", "Security and licence", "Безопасность и лицензия"), Items =
                {
                    Set("security", new Tri("Windows Güvenliği", "Windows Security", "Безопасность Windows"), "windowsdefender:", "3 Setup/1, 6 Windows/31-33, 8 Advanced/1-5 yerine", new Tri("Virüs koruması ve güvenlik duvarı durumu", "Virus protection and firewall status", "Состояние антивируса и брандмауэра")),
                    Exe("bitlocker", new Tri("BitLocker", "BitLocker", "BitLocker"), "control.exe", "/name Microsoft.BitLockerDriveEncryption", "3 Setup/3-4 yerine", new Tri("Sürücü şifreleme sayfası", "Drive encryption page", "Страница шифрования дисков")),
                    Set("activation", new Tri("Etkinleştirme", "Activation", "Активация"), "ms-settings:activation", "3 Setup/5", new Tri("Windows lisans durumu", "Windows licence status", "Состояние лицензии Windows")),
                    Set("update", new Tri("Windows Update", "Windows Update", "Центр обновления Windows"), "ms-settings:windowsupdate", "2 Refresh/5", new Tri("Güncellemeleri denetle", "Check for updates", "Проверить обновления"))
                } },
                new ToolGroup { Title = new Tri("Virüs taraması", "Virus scan", "Проверка на вирусы"), Items =
                {
                    Inner("scanquick", new Tri("Hızlı tarama", "Quick scan", "Быстрая проверка"), "yeni", new Tri("Microsoft Defender en çok bulaşılan yerlere bakar, birkaç dakika sürer", "Microsoft Defender checks the most common places, takes a few minutes", "Microsoft Defender проверяет самые частые места, несколько минут")),
                    Inner("scanfolder", new Tri("Klasör tara", "Scan a folder", "Проверить папку"), "yeni", new Tri("Seçtiğin klasörü veya sürücüyü Defender ile tarar", "Scans the folder or drive you choose with Defender", "Проверяет выбранную папку или диск через Defender")),
                    Inner("scanfull", new Tri("Tam tarama", "Full scan", "Полная проверка"), "yeni", new Tri("Bütün dosyaları tarar, saatler sürebilir", "Scans every file, can take hours", "Проверяет все файлы, может занять часы"))
                } },
                new ToolGroup { Title = new Tri("Bakım ve onarım", "Maintenance and repair", "Обслуживание и восстановление"), Items =
                {
                    Inner("restorepoint", new Tri("Geri yükleme noktası oluştur", "Create a restore point", "Создать точку восстановления"), "6 Windows/36", new Tri("Sistem ayarlarının bugünkü hâlini kaydeder", "Saves the current state of system settings", "Сохраняет текущее состояние системы")),
                    Exe("rstrui", new Tri("Sistem Geri Yükleme", "System Restore", "Восстановление системы"), "rstrui.exe", "", "6 Windows/36", new Tri("Eski bir noktaya dönme sihirbazı", "Wizard for going back to an earlier point", "Мастер возврата к более ранней точке")),
                    Exe("protection", new Tri("Sistem koruması ayarları", "System protection settings", "Параметры защиты системы"), "SystemPropertiesProtection.exe", "", "6 Windows/36", new Tri("Geri yüklemeyi açma ve disk payı", "Turn restore on and set its disk share", "Включение и объём диска")),
                    Inner("sfc", new Tri("Sistem dosyalarını onar", "Repair system files", "Восстановить системные файлы"), "yeni", new Tri("DISM ve SFC'yi ayrı pencerede çalıştırır, 10-30 dakika sürebilir", "Runs DISM and SFC in a window, can take 10-30 minutes", "Запускает DISM и SFC в окне, занимает 10–30 минут")),
                    Inner("componentclean", new Tri("Eski güncelleme dosyalarını temizle", "Clean old update files", "Очистить старые файлы обновлений"), "yeni", new Tri("DISM bileşen temizliği; kurulu güncellemeler kalır", "DISM component cleanup; installed updates stay", "Очистка компонентов DISM; установленные обновления остаются")),
                    Exe("cleanmgr", new Tri("Disk Temizleme", "Disk Cleanup", "Очистка диска"), "cleanmgr.exe", "", "6 Windows/35", new Tri("Windows.old ve güncelleme önbelleği için", "For Windows.old and the update cache", "Для Windows.old и кэша обновлений")),
                    Exe("mdsched", new Tri("Bellek testi", "Memory test", "Проверка памяти"), "mdsched.exe", "", "1 Check/7 yerine", new Tri("Windows Bellek Tanılama; yeniden başlatma ister", "Windows Memory Diagnostic; needs a restart", "Средство проверки памяти; требуется перезагрузка")),
                    Inner("flushdns", new Tri("DNS önbelleğini temizle", "Flush the DNS cache", "Очистить кэш DNS"), "yeni", new Tri("Açılmayan siteler için ilk adım", "First step when a site does not open", "Первый шаг, если сайт не открывается")),
                    Set("recovery", new Tri("Bu bilgisayarı sıfırla", "Reset this PC", "Вернуть ПК в исходное состояние"), "ms-settings:recovery", "2 Refresh/1", new Tri("Windows kurtarma sayfası", "Windows recovery page", "Страница восстановления Windows")),
                    Inner("firmware", new Tri("BIOS/UEFI'ye yeniden başlat", "Restart into BIOS/UEFI", "Перезагрузить в BIOS/UEFI"), "1 Check/5, 2 Refresh/7", new Tri("Açık programları kapatıp BIOS ekranına girer", "Closes open programs and enters the BIOS screen", "Закрывает программы и открывает экран BIOS")),
                    Inner("chkdsk", new Tri("Diski denetle", "Check the drive", "Проверить диск"), "yeni", new Tri("Windows sürücüsünü çalışırken tarar (chkdsk /scan)", "Scans the Windows drive while it is in use (chkdsk /scan)", "Проверяет диск Windows без перезагрузки (chkdsk /scan)")),
                    Inner("optimize", new Tri("Diski iyileştir", "Optimise the drive", "Оптимизировать диск"), "yeni", new Tri("SSD'de TRIM, eski diskte birleştirme yapar", "TRIM on an SSD, defragmentation on a hard disk", "TRIM для SSD, дефрагментация для HDD")),
                    Inner("docache", new Tri("Güncelleme paylaşım önbelleğini temizle", "Clear the update sharing cache", "Очистить кэш доставки обновлений"), "yeni", new Tri("Teslim İyileştirme dosyalarını siler", "Deletes Delivery Optimization files", "Удаляет файлы оптимизации доставки")),
                    Inner("netreset", new Tri("İnternet bağlantısını onar", "Repair the internet connection", "Исправить подключение к интернету"), "yeni", new Tri("Winsock'u sıfırlar, sonra yeniden başlatman gerekir. Bazı VPN programlarını yeniden kurman gerekebilir", "Resets Winsock, a restart is needed afterwards. Some VPN programs may need to be installed again", "Сбрасывает Winsock, затем нужна перезагрузка. Некоторые VPN придётся установить заново")),
                    Set("nettrouble", new Tri("Ağ durumu ve sıfırlama", "Network status and reset", "Состояние и сброс сети"), "ms-settings:network-status", "yeni", new Tri("Windows'un ağ sayfası", "The Windows network page", "Страница сети Windows")),
                    Set("troubleshoot", new Tri("Windows sorun gidericileri", "Windows troubleshooters", "Средства устранения неполадок"), "ms-settings:troubleshoot", "yeni", new Tri("Ses, yazıcı, güncelleme gibi sorunlar için", "For sound, printer, update and other problems", "Для проблем со звуком, принтером, обновлениями")),
                    Set("storagesense", new Tri("Depolama Algılayıcısı", "Storage Sense", "Контроль памяти"), "ms-settings:storagesense", "yeni", new Tri("Windows'un kendi otomatik temizliği", "Automatic cleanup by Windows itself", "Автоматическая очистка самой Windows")),
                    User("storecache", new Tri("Mağaza önbelleğini temizle", "Clear the Store cache", "Очистить кэш Microsoft Store"), "WSReset.exe", new Tri("Mağaza açılmıyor veya indirmiyorsa; LTSC sürümünde mağaza yoktur", "When the Store does not open or download; the LTSC edition has none", "Если Store не открывается или не загружает; в LTSC его нет")),
                    Set("optionalupdates", new Tri("İsteğe bağlı sürücü güncellemeleri", "Optional driver updates", "Необязательные обновления драйверов"), "ms-settings:windowsupdate-optionalupdates", "yeni", new Tri("Windows Update'in önerdiği ek sürücüler", "Extra drivers offered by Windows Update", "Дополнительные драйверы из Центра обновления")),
                    Inner("iconcache", new Tri("Simgeleri yenile", "Refresh the icons", "Обновить значки"), "yeni", new Tri("Bozuk veya boş görünen simgeler için", "For broken or blank icons", "Для испорченных или пустых значков")),
                    Inner("taskbarundo", new Tri("Görev çubuğunu onar", "Repair the taskbar", "Восстановить панель задач"), "yeni", new Tri("Bu uygulamayla yaptığın görev çubuğu ayarlarını geri alır", "Undoes the taskbar settings made with this app", "Отменяет параметры панели задач, сделанные здесь")),
                    Set("taskbarpage", new Tri("Görev çubuğu ayarları", "Taskbar settings", "Параметры панели задач"), "ms-settings:taskbar", "yeni", new Tri("Windows'un görev çubuğu sayfası", "The Windows taskbar page", "Страница панели задач Windows")),
                    Inner("battery", new Tri("Pil raporu", "Battery report", "Отчёт о батарее"), "yeni", new Tri("Pilin ilk ve şimdiki kapasitesi; tarayıcıda açılır", "Original and current battery capacity; opens in the browser", "Исходная и текущая ёмкость; откроется в браузере")),
                    Inner("winsat", new Tri("Windows hız testi", "Windows speed test", "Тест скорости Windows"), "yeni", new Tri("İşlemci, bellek ve diski ölçer; birkaç dakika sürer, bu sırada bilgisayarı kullanma", "Measures processor, memory and disk; takes minutes, do not use the PC meanwhile", "Измеряет процессор, память и диск; несколько минут, не используйте ПК"))
                } },
                new ToolGroup { Title = new Tri("Windows araç kutusu", "Windows toolbox", "Набор инструментов Windows"), Items =
                {
                    Inner("snip", new Tri("Ekran alıntısı", "Screen snip", "Снимок экрана"), "yeni", new Tri("Ekranın bir parçasının resmini alır", "Takes a picture of part of the screen", "Делает снимок части экрана")),
                    Set("screenshots", new Tri("Ekran görüntüleri klasörü", "Screenshots folder", "Папка снимков экрана"), "shell:Screenshots", "yeni", new Tri("Win+PrtScn ile alınan resimler", "Pictures taken with Win+PrtScn", "Снимки, сделанные Win+PrtScn")),
                    User("notepad", new Tri("Not Defteri", "Notepad", "Блокнот"), "notepad.exe", new Tri("Hızlı not", "Quick note", "Быстрая заметка")),
                    User("calc", new Tri("Hesap Makinesi", "Calculator", "Калькулятор"), "calc.exe", new Tri("Windows hesap makinesi", "Windows calculator", "Калькулятор Windows")),
                    User("magnify", new Tri("Büyüteç", "Magnifier", "Экранная лупа"), "magnify.exe", new Tri("Ekranı yakınlaştırır", "Zooms the screen", "Увеличивает экран")),
                    User("osk", new Tri("Ekran klavyesi", "On-screen keyboard", "Экранная клавиатура"), "osk.exe", new Tri("Fareyle yazmak için", "For typing with the mouse", "Для ввода мышью")),
                    User("charmap", new Tri("Karakter eşlem", "Character map", "Таблица символов"), "charmap.exe", new Tri("Özel işaretleri kopyala", "Copy special characters", "Копирование особых символов")),
                    User("captions", new Tri("Canlı altyazılar", "Live captions", "Живые субтитры"), "LiveCaptions.exe", new Tri("Bilgisayardaki sesi yazıya döker, Windows 11", "Turns sound on the PC into text, Windows 11", "Превращает звук ПК в текст, Windows 11")),
                    Set("defaultapps", new Tri("Varsayılan uygulamalar", "Default apps", "Приложения по умолчанию"), "ms-settings:defaultapps", "yeni", new Tri("Tarayıcı ve dosya türleri hangi programla açılsın", "Which program opens web pages and files", "Чем открывать страницы и файлы")),
                    Set("notifications", new Tri("Bildirim ayarları", "Notification settings", "Параметры уведомлений"), "ms-settings:notifications", "yeni", new Tri("Açılır mesajların Windows sayfası", "Windows page for pop-up messages", "Страница Windows для всплывающих сообщений")),
                    Set("quiet", new Tri("Odaklanma yardımı", "Focus assist", "Фокусировка внимания"), "ms-settings:quiethours", "yeni", new Tri("Oyunda veya işte bildirimleri sustur", "Mute notifications while playing or working", "Отключить уведомления в игре или работе")),
                    Set("storesettings", new Tri("Microsoft Store", "Microsoft Store", "Microsoft Store"), "ms-windows-store:", "yeni", new Tri("Mağazayı açar; LTSC sürümünde mağaza yoktur", "Opens the shop; the LTSC edition has none", "Открывает магазин; в LTSC его нет")),
                    Exe("devmgmt", new Tri("Aygıt Yöneticisi", "Device Manager", "Диспетчер устройств"), "devmgmt.msc", "", "yeni", new Tri("Sorunlu donanım ve sürücüler", "Hardware and driver problems", "Проблемы оборудования и драйверов")),
                    Exe("diskmgmt", new Tri("Disk Yönetimi", "Disk Management", "Управление дисками"), "diskmgmt.msc", "", "yeni", new Tri("Bölümler ve sürücü harfleri", "Partitions and drive letters", "Разделы и буквы дисков")),
                    Exe("services", new Tri("Hizmetler", "Services", "Службы"), "services.msc", "", "yeni", new Tri("Windows'un bütün servis listesi", "The full Windows service list", "Полный список служб Windows")),
                    Exe("taskschd", new Tri("Görev Zamanlayıcı", "Task Scheduler", "Планировщик заданий"), "taskschd.msc", "", "yeni", new Tri("Zamanlanmış görevlerin tamamı", "All scheduled tasks", "Все запланированные задания")),
                    Exe("resmon", new Tri("Kaynak İzleyicisi", "Resource Monitor", "Монитор ресурсов"), "resmon.exe", "", "yeni", new Tri("Diski veya ağı hangi program kullanıyor", "Which program uses the disk or network", "Какая программа занимает диск или сеть")),
                    Exe("reliability", new Tri("Güvenilirlik geçmişi", "Reliability history", "Журнал стабильности"), "perfmon.exe", "/rel", "yeni", new Tri("Çökmeler ve hatalar gün gün", "Crashes and errors by day", "Сбои и ошибки по дням")),
                    Exe("eventvwr", new Tri("Olay Görüntüleyicisi", "Event Viewer", "Просмотр событий"), "eventvwr.msc", "", "yeni", new Tri("Ayrıntılı Windows kayıtları", "Detailed Windows logs", "Подробные журналы Windows")),
                    Exe("msinfo", new Tri("Sistem Bilgisi", "System Information", "Сведения о системе"), "msinfo32.exe", "", "yeni", new Tri("Donanım ve sürücülerin tam dökümü", "Full list of hardware and drivers", "Полный список оборудования и драйверов")),
                    Exe("dxdiag", new Tri("DirectX tanılama", "DirectX diagnostics", "Диагностика DirectX"), "dxdiag.exe", "", "yeni", new Tri("Ekran kartı ve ses bilgisi", "Graphics and sound details", "Сведения о графике и звуке"))
                } },
                new ToolGroup { Title = new Tri("Xyron araçları", "Xyron tools", "Инструменты Xyron"), Items =
                {
                    Inner("tuner", new Tri("Oyun önceliği ve çekirdekleri", "Game priority and cores", "Приоритет и ядра для игры"), "8 Advanced/8-10", new Tri("Çalışan programa öncelik ve çekirdek ata; program kapanınca biter", "Give a running program priority and cores; ends when it closes", "Приоритет и ядра для запущенной программы; действует до её закрытия")),
                    Inner("timer", new Tri("Zamanlayıcı hassasiyeti", "Timer precision", "Точность таймера"), "6 Windows/30", new Tri("Uygulama açıkken 0,5 ms zamanlayıcı ister", "Asks for a 0.5 ms timer while the app is open", "Запрашивает таймер 0,5 мс, пока приложение открыто")),
                    Inner("largefiles", new Tri("Büyük dosyaları bul", "Find large files", "Найти большие файлы"), "yeni", new Tri("Çok yer kaplayan dosyaları listeler; seçtiğini Geri Dönüşüm Kutusu'na atar", "Lists files that take a lot of space; moves chosen ones to the Recycle Bin", "Показывает большие файлы; выбранные перемещает в корзину")),
                    Inner("duplicates", new Tri("Yinelenen dosyaları bul", "Find duplicate files", "Найти одинаковые файлы"), "yeni", new Tri("İçeriği birebir aynı olan dosyaları bulur", "Finds files with exactly the same content", "Находит файлы с одинаковым содержимым")),
                    Inner("minibar", new Tri("Masaüstü çubuğu", "Desktop bar", "Панель на рабочем столе"), "yeni", new Tri("RAM, hızlandırma ve sık araçlar için küçük pencere", "Small window with memory, boost and common tools", "Небольшое окно: память, ускорение и инструменты")),
                    Inner("unattend", new Tri("Kurulum yanıt dosyası", "Setup answer file", "Файл ответов установки"), "2 Refresh/4", new Tri("Temiz kurulum için autounattend.xml oluşturur", "Creates autounattend.xml for a clean install", "Создаёт autounattend.xml для чистой установки")),
                    Inner("driverpage", new Tri("Anakart/bilgisayar destek sayfası", "Motherboard or PC support page", "Страница поддержки ПК или платы"), "1 Check/4, 2 Refresh/6", new Tri("Modelini web'de aratır; BIOS ve ağ sürücüsü için", "Searches the web for your model; for BIOS and network drivers", "Ищет вашу модель в интернете; для BIOS и сетевых драйверов"))
                } },
                new ToolGroup { Title = new Tri("Windows ayar sayfaları", "Windows settings pages", "Страницы параметров Windows"), Items =
                {
                    Set("display", new Tri("Ekran ve yenileme hızı", "Display and refresh rate", "Экран и частота обновления"), "ms-settings:display", "5 Graphics/12, 6 Windows/12", new Tri("Çözünürlük ve ölçek", "Resolution and scale", "Разрешение и масштаб")),
                    Set("graphics", new Tri("Grafik ayarları", "Graphics settings", "Параметры графики"), "ms-settings:display-advancedgraphics", "5 Graphics/13", new Tri("Uygulama başına ekran kartı", "Graphics card per app", "Видеокарта для каждого приложения")),
                    Set("gamemode", new Tri("Oyun Modu", "Game Mode", "Игровой режим"), "ms-settings:gaming-gamemode", "6 Windows/10", new Tri("Windows'un kendi sayfası", "Windows' own page", "Страница Windows")),
                    Exe("mouse", new Tri("Fare özellikleri", "Mouse properties", "Свойства мыши"), "control.exe", "main.cpl,,2", "6 Windows/11", new Tri("İşaretçi hızı ve ivme", "Pointer speed and acceleration", "Скорость и ускорение указателя")),
                    Exe("sound", new Tri("Ses aygıtları", "Sound devices", "Звуковые устройства"), "control.exe", "mmsys.cpl", "6 Windows/23, 6 Windows/24", new Tri("Ses yüksekliği eşitleme, sürücü destekliyorsa Geliştirmeler sekmesindedir", "Loudness equalisation is on the Enhancements tab if your driver offers it", "Тонкомпенсация находится на вкладке «Улучшения», если её поддерживает драйвер")),
                    Exe("powercfg", new Tri("Güç seçenekleri", "Power options", "Электропитание"), "control.exe", "powercfg.cpl", "6 Windows/29", new Tri("Güç planları", "Power plans", "Планы питания")),
                    Set("date", new Tri("Tarih ve saat", "Date and time", "Дата и время"), "ms-settings:dateandtime", "3 Setup/6", new Tri("Saat dilimi ve eşitleme", "Time zone and sync", "Часовой пояс и синхронизация")),
                    Set("startupapps", new Tri("Başlangıç uygulamaları", "Startup apps", "Автозагрузка"), "ms-settings:startupapps", "3 Setup/7", new Tri("Mağaza uygulamaları da görünür", "Also shows Store apps", "Показывает и приложения Store")),
                    Exe("taskmgr", new Tri("Görev Yöneticisi", "Task Manager", "Диспетчер задач"), "taskmgr.exe", "", "3 Setup/8, 6 Windows/18", new Tri("Çalışan programlar", "Running programs", "Запущенные программы")),
                    Set("features", new Tri("İsteğe bağlı özellikler", "Optional features", "Дополнительные компоненты"), "ms-settings:optionalfeatures", "6 Windows/17", new Tri("Windows ek bileşenleri", "Extra Windows components", "Дополнительные компоненты Windows")),
                    Exe("oldfeatures", new Tri("Windows özelliklerini aç/kapat", "Turn Windows features on or off", "Включение компонентов Windows"), "optionalfeatures.exe", "", "6 Windows/15", new Tri("Hyper-V, .NET 3.5 ve benzerleri", "Hyper-V, .NET 3.5 and others", "Hyper-V, .NET 3.5 и другие")),
                    Set("appsfeatures", new Tri("Yüklü uygulamalar", "Installed apps", "Установленные приложения"), "ms-settings:appsfeatures", "6 Windows/14, 6 Windows/16", new Tri("Windows'un kendi listesi", "Windows' own list", "Список Windows")),
                    Exe("accounts", new Tri("Kullanıcı hesapları", "User accounts", "Учётные записи"), "netplwiz.exe", "", "2 Refresh/2", new Tri("Hesapları yönet", "Manage accounts", "Управление учётными записями"))
                } },
                new ToolGroup { Title = new Tri("Klasörler", "Folders", "Папки"), Items =
                {
                    Set("startmenu", new Tri("Başlat menüsü (sen)", "Start menu (you)", "Меню «Пуск» (вы)"), "shell:Programs", "6 Windows/2, 6 Windows/3", new Tri("Kısayollarını düzenle", "Tidy your shortcuts", "Ваши ярлыки")),
                    Set("startmenuall", new Tri("Başlat menüsü (herkes)", "Start menu (everyone)", "Меню «Пуск» (все)"), "shell:Common Programs", "6 Windows/3", new Tri("Tüm kullanıcıların kısayolları", "Shortcuts for all users", "Ярлыки всех пользователей")),
                    Set("startup", new Tri("Başlangıç klasörü", "Startup folder", "Папка автозагрузки"), "shell:Startup", "6 Windows/3", new Tri("Oturum açınca çalışanlar", "Runs at sign-in", "Запускается при входе")),
                    Set("recycle", new Tri("Geri Dönüşüm Kutusu", "Recycle Bin", "Корзина"), "shell:RecycleBinFolder", "6 Windows/3", new Tri("Silinen dosyalar", "Deleted files", "Удалённые файлы"))
                } },
                new ToolGroup { Title = new Tri("Test ve ölçüm", "Testing and monitoring", "Тесты и мониторинг"), Items =
                {
                    Web("cpuz", "CPU-Z", "https://www.cpuid.com/softwares/cpu-z.html", "1 Check/2", "İşlemci ve RAM bilgisi", "CPU and memory details", "Сведения о процессоре и памяти"),
                    Web("gpuz", "GPU-Z", "https://www.techpowerup.com/gpuz/", "1 Check/3", "Ekran kartı bilgisi", "Graphics card details", "Сведения о видеокарте"),
                    Web("hwinfo", "HWiNFO", "https://www.hwinfo.com/download/", "1 Check/9", "Sıcaklık ve sensörler", "Temperatures and sensors", "Температуры и датчики"),
                    Web("prime95", "Prime95", "https://www.mersenne.org/download/", "1 Check/6", "İşlemci yük testi; sıcaklığı izle", "CPU stress test; watch temperatures", "Нагрузочный тест CPU; следите за температурой"),
                    Web("furmark", "FurMark", "https://geeks3d.com/furmark/", "1 Check/8", "Ekran kartı yük testi; sıcaklığı izle", "GPU stress test; watch temperatures", "Нагрузочный тест GPU; следите за температурой"),
                    Web("frameview", "NVIDIA FrameView", "https://www.nvidia.com/en-us/geforce/technologies/frameview/", "4 Installers/1", "FPS ve güç ölçümü", "FPS and power measurement", "Измерение FPS и мощности"),
                    Web("autoruns", "Autoruns", "https://learn.microsoft.com/sysinternals/downloads/autoruns", "6 Windows/34", "Microsoft'un ayrıntılı başlangıç listesi", "Microsoft's detailed startup list", "Подробный список автозапуска от Microsoft"),
                    Web("testufo", "TestUFO", "https://www.testufo.com/", "7 Hardware/6", "Monitör hareket ve yenileme testi", "Monitor motion and refresh test", "Тест движения и частоты монитора"),
                    Web("mousetest", "TestUFO Mouse Rate", "https://www.testufo.com/mouserate", "7 Hardware/3", "Fare Hz ölçümü (tarayıcıda)", "Mouse polling rate in the browser", "Частота опроса мыши в браузере"),
                    Web("padtest", "Gamepad Tester", "https://hardwaretester.com/gamepad", "7 Hardware/5", "Oyun kolu testi (tarayıcıda)", "Controller test in the browser", "Проверка геймпада в браузере"),
                    Web("bufferbloat", "Waveform Bufferbloat Test", "https://www.waveform.com/tools/bufferbloat", "7 Hardware/7", "Yük altında internet gecikmesi", "Internet latency under load", "Задержка интернета под нагрузкой"),
                    Web("pcpartpicker", "PCPartPicker", "https://pcpartpicker.com/", "7 Hardware/8", "Parça uyumluluk ve fiyat", "Part compatibility and prices", "Совместимость и цены комплектующих")
                } },
                new ToolGroup { Title = new Tri("Sürücüler ve ekran kartı", "Drivers and graphics", "Драйверы и видеокарта"), Items =
                {
                    Web("nvidia", "NVIDIA sürücüleri", "https://www.nvidia.com/Download/index.aspx", "5 Graphics/2-4", "Resmi sürücü sayfası", "Official driver page", "Официальная страница драйверов"),
                    Web("nvidiaapp", "NVIDIA App", "https://www.nvidia.com/en-us/software/nvidia-app/", "4 Installers/1, 5 Graphics/4", "Sürücü ve oyun ayarları", "Drivers and game settings", "Драйверы и настройки игр"),
                    Web("amd", "AMD sürücüleri", "https://www.amd.com/en/support/download/drivers.html", "5 Graphics/2-3, 5 Graphics/5", "Resmi sürücü sayfası", "Official driver page", "Официальная страница драйверов"),
                    Web("intel", "Intel sürücüleri", "https://www.intel.com/content/www/us/en/download-center/home.html", "5 Graphics/2-3, 5 Graphics/6", "Resmi sürücü sayfası", "Official driver page", "Официальная страница драйверов"),
                    Web("dell", "Dell destek", "https://www.dell.com/support/home/", "2 Refresh/6", "Dell/Alienware sürücü ve BIOS", "Dell/Alienware drivers and BIOS", "Драйверы и BIOS Dell/Alienware"),
                    Web("ddu", "Display Driver Uninstaller", "https://www.wagnardsoft.com/display-driver-uninstaller-DDU-", "5 Graphics/1", "Sorunlu sürücüyü güvenli kipte temizler; önce yeni sürücüyü indir", "Removes a broken driver in safe mode; download the new driver first", "Удаляет драйвер в безопасном режиме; сначала скачайте новый"),
                    Web("npi", "NVIDIA Profile Inspector", "https://github.com/Orbmu2k/nvidiaProfileInspector/releases", "4 Installers/3, 5 Graphics/4, 8 Advanced/7", "ReBAR ve oyun başına sürücü profili", "ReBAR and per-game driver profiles", "ReBAR и профили драйвера для игр"),
                    Web("cru", "Custom Resolution Utility", "https://www.monitortests.com/forum/Thread-Custom-Resolution-Utility-CRU", "4 Installers/5", "Özel çözünürlük ve yenileme hızı", "Custom resolutions and refresh rates", "Пользовательские разрешения и частоты"),
                    Web("directx", "DirectX Runtime (June 2010)", "https://www.microsoft.com/en-us/download/details.aspx?id=8109", "5 Graphics/10", "Eski oyunlar için; Microsoft", "For old games; Microsoft", "Для старых игр; Microsoft"),
                    Web("vcredist", "Visual C++ Redistributable", "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist", "5 Graphics/11", "Desteklenen güncel sürümler; Microsoft", "Supported current versions; Microsoft", "Поддерживаемые версии; Microsoft")
                } },
                new ToolGroup { Title = new Tri("Windows kurulumu", "Windows installation", "Установка Windows"), Items =
                {
                    Web("win10", "Windows 10", "https://www.microsoft.com/software-download/windows10", "2 Refresh/3", "Microsoft Medya Oluşturma Aracı", "Microsoft Media Creation Tool", "Средство создания носителя Microsoft"),
                    Web("win11", "Windows 11", "https://www.microsoft.com/software-download/windows11", "2 Refresh/3", "Microsoft Medya Oluşturma Aracı", "Microsoft Media Creation Tool", "Средство создания носителя Microsoft"),
                    Web("webview", "Edge WebView2", "https://developer.microsoft.com/microsoft-edge/webview2/", "6 Windows/20", "WebView silindiyse onarmak için", "To repair a removed WebView", "Для восстановления удалённого WebView")
                } },
                new ToolGroup { Title = new Tri("Program indirme sayfaları", "Program download pages", "Страницы загрузки программ"), Items =
                {
                    App("steam", "Steam", "https://store.steampowered.com/about/"), App("epic", "Epic Games", "https://store.epicgames.com/download"),
                    App("ea", "EA app", "https://www.ea.com/ea-app"), App("ubisoft", "Ubisoft Connect", "https://www.ubisoft.com/ubisoft-connect/download"),
                    App("battlenet", "Battle.net", "https://download.battle.net/"), App("rockstar", "Rockstar Games Launcher", "https://www.rockstargames.com/downloads"),
                    App("gog", "GOG Galaxy", "https://www.gog.com/galaxy"), App("valorant", "VALORANT", "https://playvalorant.com/"),
                    App("lol", "League of Legends", "https://www.leagueoflegends.com/"), App("tarkov", "Escape from Tarkov", "https://www.escapefromtarkov.com/"),
                    App("roblox", "Roblox", "https://www.roblox.com/download"), App("discord", "Discord", "https://discord.com/download"),
                    App("spotify", "Spotify", "https://www.spotify.com/download/windows/"), App("obs", "OBS Studio", "https://obsproject.com/download"),
                    App("chrome", "Google Chrome", "https://www.google.com/chrome/"), App("firefox", "Firefox", "https://www.mozilla.org/firefox/new/"),
                    App("brave", "Brave", "https://brave.com/download/"), App("7zip", "7-Zip", "https://www.7-zip.org/download.html"),
                    App("notepadpp", "Notepad++", "https://notepad-plus-plus.org/downloads/"), App("potplayer", "PotPlayer", "https://potplayer.tv/"),
                    App("logitech", "Logitech Onboard Memory Manager", "https://support.logi.com/hc/articles/360059641133"),
                    Web("afterburner", "MSI Afterburner", "https://www.msi.com/Landing/afterburner/graphics-cards", "4 Installers/2", "Resmi indirme sayfası", "Official download page", "Официальная страница загрузки"),
                    Web("moreclock", "MoreClockTool", "https://www.igorslab.de/en/", "4 Installers/4", "AMD kart ayarı; yapımcının sitesi", "AMD card tuning; maker's site", "Настройка карт AMD; сайт автора")
                } }
            };
        }
    }
}
