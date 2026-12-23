using System.Collections.Generic;
using System.Linq;
using Xyron.Core;

namespace Xyron.Catalog
{
    public static partial class Tweaks
    {
        private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string ClsId = @"Software\Classes\CLSID\";

        private static IEnumerable<B> Look()
        {
            const Category C = Category.Look;

            yield return new B("look.dark", C, Opt, Restart.None, "6 Windows/5, 6 Windows/22")
                .Title("Koyu tema", "Dark theme", "Тёмная тема")
                .What("Windows ve destekleyen uygulamalar koyu renge geçer.", "Windows and apps that support it switch to dark colours.", "Windows и поддерживающие приложения переключаются на тёмные цвета.")
                .NoSide()
                .Dword(B.CU, Personalize, "AppsUseLightTheme", 0)
                .Dword(B.CU, Personalize, "SystemUsesLightTheme", 0);

            yield return new B("look.transparency", C, Opt, Restart.None, "6 Windows/5, 6 Windows/22")
                .Title("Saydamlık efektini kapat", "Turn off transparency", "Отключить прозрачность")
                .What("Görev çubuğu ve menülerdeki bulanık saydamlığı kaldırır. Ekran kartı yükünü az da olsa düşürür.", "Removes the blurred transparency of the taskbar and menus. Slightly reduces GPU load.", "Убирает размытую прозрачность панели задач и меню. Немного снижает нагрузку на видеокарту.")
                .NoSide().Dword(B.CU, Personalize, "EnableTransparency", 0);

            yield return new B("look.accent", C, Opt, Restart.SignOut, "6 Windows/5, 6 Windows/22")
                .Title("Siyah vurgu rengi", "Black accent colour", "Чёрный цвет акцента")
                .What("Görev çubuğu, Başlat ve pencere başlıklarındaki rengi siyah/koyu gri yapar. Koyu temayla birlikte kullan.", "Makes the taskbar, Start and title bars black/dark grey. Use it together with the dark theme.", "Делает панель задач, «Пуск» и заголовки окон чёрными/тёмно-серыми. Используйте с тёмной темой.")
                .Side("Seçili öğelerin rengi daha az belirgin olur.", "Selected items stand out less.", "Выделенные элементы менее заметны.")
                .Dword(B.CU, Personalize, "ColorPrevalence", 1)
                .Bin(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", "646464006B6B6B00" + "000000000000000000000000000000000000000000000000")
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "StartColorMenu", 0)
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentColorMenu", 0)
                .Dword(B.CU, @"Software\Microsoft\Windows\DWM", "EnableWindowColorization", 1)
                .Dword(B.CU, @"Software\Microsoft\Windows\DWM", "AccentColor", 0xff191919)
                .Dword(B.CU, @"Software\Microsoft\Windows\DWM", "ColorizationColor", 0xc4191919)
                .Dword(B.CU, @"Software\Microsoft\Windows\DWM", "ColorizationAfterglow", 0xc4191919);

            yield return new B("look.blackdesktop", C, Opt, Restart.SignOut, "6 Windows/6, 6 Windows/22")
                .Title("Düz siyah masaüstü", "Plain black desktop", "Чёрный рабочий стол")
                .What("Duvar kâğıdı yerine düz siyah renk kullanır. Resim dosyası oluşturmaz.", "Uses plain black instead of a wallpaper. Creates no image file.", "Использует чёрный цвет вместо обоев. Файлы изображений не создаёт.")
                .Side("Duvar kâğıdın gizlenir; Geri al eski ayarı döndürür.", "Your wallpaper is hidden; Undo brings the old setting back.", "Обои скрываются; «Отменить» вернёт прежний параметр.")
                .Text(B.CU, @"Control Panel\Desktop", "WallPaper", "")
                .Text(B.CU, @"Control Panel\Colors", "Background", "0 0 0")
                .Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers", "BackgroundType", 1);

            yield return new B("look.wallpaperquality", C, Opt, Restart.SignOut, New)
                .Title("Duvar kâğıdını sıkıştırma", "Do not compress the wallpaper", "Не сжимать обои")
                .What("Windows JPEG duvar kâğıtlarını %85 kaliteye düşürür. Bu ayar %100'de tutar. Resmi sonradan yeniden seç.", "Windows reduces JPEG wallpapers to 85% quality. This keeps 100%. Pick the image again afterwards.", "Windows снижает качество JPEG-обоев до 85%. Параметр сохраняет 100%. После этого выберите изображение заново.")
                .NoSide().Dword(B.CU, @"Control Panel\Desktop", "JPEGImportQuality", 100);

            yield return new B("look.startupsound", C, Opt, Restart.None, "6 Windows/22")
                .Title("Açılış sesini kapat", "Turn off the startup sound", "Отключить звук запуска")
                .What("Windows açılırken çalan sesi kapatır.", "Turns off the sound that plays when Windows starts.", "Отключает звук при запуске Windows.")
                .NoSide()
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 1)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\EditionOverrides", "UserSetting_DisableStartupSound", 1);

            yield return new B("look.sounds", C, Opt, Restart.None, "6 Windows/22")
                .Title("Sistem seslerini kapat", "Turn off system sounds", "Отключить системные звуки")
                .What("Bildirim, hata ve USB takma sesleri gibi Windows seslerini susturur (ses düzeni: Yok).", "Silences Windows sounds such as notifications, errors and USB connect (sound scheme: None).", "Отключает звуки Windows: уведомления, ошибки, подключение USB (схема «Без звука»).")
                .Side("Pil azaldı uyarısının sesi de susar.", "The low-battery sound is silenced too.", "Звук разряда батареи тоже отключается.")
                .Add(s => Dynamic.SilentSounds(s));

            yield return new B("look.ducking", C, Opt, Restart.None, "6 Windows/22")
                .Title("Görüşmede diğer sesleri kısma", "Do not lower other sounds during calls", "Не приглушать звуки во время звонков")
                .What("Discord veya Teams'te konuşurken oyun ve müzik sesi otomatik kısılmaz.", "Game and music volume is not lowered while you talk on Discord or Teams.", "Громкость игр и музыки не снижается во время разговора в Discord или Teams.")
                .NoSide().Dword(B.CU, @"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3);

            yield return new B("look.recyclebin", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Geri Dönüşüm Kutusu'nu masaüstünden gizle", "Hide the Recycle Bin from the desktop", "Скрыть Корзину с рабочего стола")
                .What("Simgeyi gizler; kutu çalışmaya devam eder. Araçlar bölümünden açabilirsin.", "Hides the icon; the bin keeps working. You can open it from Tools.", "Скрывает значок; Корзина продолжает работать. Открыть можно из «Инструментов».")
                .NoSide().Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{645FF040-5081-101B-9F08-00AA002F954E}", 1);
        }

        private static IEnumerable<B> TaskbarItems()
        {
            const Category C = Category.Taskbar;
            const string Cdv = @"Software\Microsoft\Windows\CurrentVersion\";

            yield return new B("tb.websearch", C, Must, Restart.SignOut, "8 Advanced/18 yerine, 6 Windows/22")
                .Title("Başlat menüsünde web aramasını kapat", "Turn off web search in Start", "Отключить веб-поиск в меню «Пуск»")
                .What("Başlat'ta yazdıkların Bing'e gönderilmez, yalnızca bilgisayarındaki sonuçlar çıkar. Arama hızlanır.", "What you type in Start is not sent to Bing; only results from this PC are shown. Search gets faster.", "Ввод в «Пуске» не отправляется в Bing, показываются только результаты с ПК. Поиск работает быстрее.")
                .Side("Başlat'tan doğrudan web araması yapılamaz.", "You can no longer search the web directly from Start.", "Искать в интернете прямо из «Пуска» нельзя.")
                .Dword(B.CU, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)
                .Dword(B.CU, Cdv + "Search", "BingSearchEnabled", 0);

            yield return new B("tb.highlights", C, Opt, Restart.None, "6 Windows/22")
                .Title("Arama vurgularını kapat", "Turn off search highlights", "Отключить главное в поиске")
                .What("Arama kutusundaki günlük resim ve haber önerilerini kaldırır.", "Removes the daily picture and news suggestions from the search box.", "Убирает ежедневные картинки и новости из окна поиска.")
                .NoSide().Os(19041).Dword(B.CU, Cdv + "SearchSettings", "IsDynamicSearchBoxEnabled", 0);

            yield return new B("tb.left", C, Opt, Restart.None, "6 Windows/1, 6 Windows/22")
                .Title("Görev çubuğunu sola hizala", "Align the taskbar to the left", "Выровнять панель задач влево")
                .What("Başlat düğmesi ve simgeler Windows 10'daki gibi solda durur.", "Start and the icons sit on the left, as in Windows 10.", "«Пуск» и значки находятся слева, как в Windows 10.")
                .NoSide().Os(22000).Dword(B.CU, B.Adv, "TaskbarAl", 0);

            yield return new B("tb.search", C, Opt, Restart.None, "6 Windows/1, 6 Windows/22")
                .Title("Görev çubuğunda arama kutusunu gizle", "Hide the taskbar search box", "Скрыть поиск на панели задач")
                .What("Yer açar. Arama, Win tuşuna basıp yazınca yine çalışır.", "Frees space. Search still works when you press Win and type.", "Освобождает место. Поиск работает: нажмите Win и печатайте.")
                .NoSide().Dword(B.CU, Cdv + "Search", "SearchboxTaskbarMode", 0);

            yield return new B("tb.taskview", C, Opt, Restart.None, "6 Windows/1, 6 Windows/22")
                .Title("Görev Görünümü düğmesini gizle", "Hide the Task View button", "Скрыть кнопку «Представление задач»")
                .What("Düğmeyi kaldırır; Win+Tab çalışmaya devam eder.", "Removes the button; Win+Tab keeps working.", "Убирает кнопку; Win+Tab продолжает работать.")
                .NoSide().Dword(B.CU, B.Adv, "ShowTaskViewButton", 0);

            yield return new B("tb.widgets11", C, Opt, Restart.SignOut, "6 Windows/1, 6 Windows/8, 6 Windows/22")
                .Title("Pencere öğelerini kapat (Widgets)", "Turn off Widgets", "Отключить виджеты")
                .What("Hava durumu ve haber panelini tamamen kapatır, arka plandaki WebView süreçlerini azaltır.", "Turns off the weather and news panel completely and reduces background WebView processes.", "Полностью отключает панель погоды и новостей, уменьшает число фоновых процессов WebView.")
                .Side("Win+W paneli açılmaz.", "Win+W no longer opens the panel.", "Win+W больше не открывает панель.")
                .Os(22000).Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0);

            yield return new B("tb.news10", C, Opt, Restart.SignOut, "6 Windows/1, 6 Windows/8, 6 Windows/22")
                .Title("Haberler ve ilgi alanlarını kapat", "Turn off News and interests", "Отключить новости и интересы")
                .What("Görev çubuğundaki hava durumu ve haber panelini kaldırır.", "Removes the weather and news panel from the taskbar.", "Убирает панель погоды и новостей с панели задач.")
                .NoSide().Os(19041, 21999).Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0);

            yield return new B("tb.chat", C, Opt, Restart.None, "6 Windows/1, 6 Windows/22")
                .Title("Sohbet simgesini gizle", "Hide the Chat icon", "Скрыть значок «Чат»")
                .What("Teams tabanlı Sohbet düğmesini görev çubuğundan kaldırır.", "Removes the Teams-based Chat button from the taskbar.", "Убирает кнопку «Чат» (Teams) с панели задач.")
                .NoSide().Os(22000, 22631).Dword(B.CU, B.Adv, "TaskbarMn", 0);

            yield return new B("tb.meetnow", C, Opt, Restart.SignOut, "6 Windows/1, 6 Windows/22")
                .Title("'Şimdi Toplantı Yap' simgesini gizle", "Hide the Meet Now icon", "Скрыть значок «Провести собрание»")
                .What("Saat yanındaki Skype toplantı simgesini kaldırır.", "Removes the Skype meeting icon next to the clock.", "Убирает значок собраний Skype рядом с часами.")
                .NoSide().Os(19041, 21999).Dword(B.CU, Cdv + @"Policies\Explorer", "HideSCAMeetNow", 1);

            yield return new B("tb.people", C, Opt, Restart.None, New)
                .Title("Kişiler düğmesini gizle", "Hide the People button", "Скрыть кнопку «Люди»")
                .What("Görev çubuğundaki Kişiler simgesini kaldırır.", "Removes the People icon from the taskbar.", "Убирает значок «Люди» с панели задач.")
                .NoSide().Os(16299, 21999).Dword(B.CU, B.Adv + @"\People", "PeopleBand", 0);

            yield return new B("tb.copilot", C, Opt, Restart.SignOut, "6 Windows/1, 6 Windows/9, 6 Windows/22")
                .Title("Copilot'u kapat", "Turn off Copilot", "Отключить Copilot")
                .What("Copilot düğmesini gizler ve yan paneli ilkeyle kapatır.", "Hides the Copilot button and turns off the side panel by policy.", "Скрывает кнопку Copilot и отключает боковую панель политикой.")
                .Side("Yeni sürümlerde Copilot ayrı bir uygulamadır; onu Uygulamalar bölümünden kaldır.", "In recent versions Copilot is a separate app; remove it on the Apps page.", "В новых версиях Copilot — отдельное приложение; удалите его в разделе «Приложения».")
                .Os(19045)
                .Dword(B.CU, B.Adv, "ShowCopilotButton", 0)
                .Dword(B.CU, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);

            yield return new B("tb.alltray10", C, Opt, Restart.SignOut, "6 Windows/1, 6 Windows/22")
                .Title("Bütün bildirim simgelerini göster", "Show all tray icons", "Показывать все значки в трее")
                .What("Saat yanındaki simgeler ok menüsüne saklanmaz.", "Icons next to the clock are not hidden behind the arrow.", "Значки рядом с часами не прячутся под стрелкой.")
                .Side("Çok simge varsa görev çubuğu kalabalıklaşır.", "The taskbar gets crowded if you have many icons.", "При большом числе значков панель загромождается.")
                .Os(0, 21999).Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Explorer", "EnableAutoTray", 0);

            yield return new B("tb.alltray11", C, Opt, Restart.SignOut, "6 Windows/1")
                .Title("Bütün bildirim simgelerini göster", "Show all tray icons", "Показывать все значки в трее")
                .What("Şu ana kadar görülen bütün simgeleri saat yanında gösterir. Sonradan kurulan programlar için tekrar uygula.", "Shows every icon seen so far next to the clock. Apply again for programs installed later.", "Показывает рядом с часами все известные значки. Для новых программ примените снова.")
                .Side("Çok simge varsa görev çubuğu kalabalıklaşır.", "The taskbar gets crowded if you have many icons.", "При большом числе значков панель загромождается.")
                .Os(22000).Needs(Texts.NothingToDo).Add(s => Dynamic.TrayPromote(s));

            yield return new B("tb.endtask", C, Opt, Restart.None, "6 Windows/22")
                .Title("Sağ tıkta 'Görevi sonlandır'", "'End task' on right-click", "«Снять задачу» по правому щелчку")
                .What("Görev çubuğundaki bir programa sağ tıklayınca onu zorla kapatma seçeneği ekler.", "Adds an option to force-close a program when you right-click it on the taskbar.", "Добавляет в меню программы на панели задач пункт принудительного закрытия.")
                .Side("Kaydedilmemiş işler sorulmadan kaybolur.", "Unsaved work is lost without asking.", "Несохранённая работа теряется без запроса.")
                .Os(22631).Dword(B.CU, B.Adv + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1);

            yield return new B("tb.seconds", C, Opt, Restart.SignOut, New)
                .Title("Saatte saniyeyi göster", "Show seconds in the clock", "Показывать секунды на часах")
                .What("Görev çubuğu saatine saniye ekler.", "Adds seconds to the taskbar clock.", "Добавляет секунды к часам на панели задач.")
                .Side("Dizüstünde pil kullanımı çok az artar.", "Uses slightly more battery on laptops.", "На ноутбуке чуть больше расход батареи.")
                .Dword(B.CU, B.Adv, "ShowSecondsInSystemClock", 1);

            yield return new B("tb.lastactive", C, Opt, Restart.SignOut, New)
                .Title("Simgeye tıklayınca son pencereyi aç", "Click opens the last active window", "Щелчок открывает последнее окно")
                .What("Birden çok penceresi olan programa tıklayınca küçük önizleme yerine en son kullandığın pencere gelir.", "Clicking a program with several windows opens the last used one instead of the previews.", "Щелчок по программе с несколькими окнами открывает последнее, а не миниатюры.")
                .NoSide().Dword(B.CU, B.Adv, "LastActiveClick", 1);

            yield return new B("tb.recommend", C, Opt, Restart.None, "6 Windows/22")
                .Title("Başlat'taki önerileri kapat", "Turn off recommendations in Start", "Отключить рекомендации в «Пуске»")
                .What("İpucu, uygulama ve web sitesi önerilerini Başlat menüsünden kaldırır.", "Removes tips, app and website recommendations from Start.", "Убирает советы, рекомендации приложений и сайтов из меню «Пуск».")
                .NoSide().Os(22621)
                .Dword(B.CU, B.Adv, "Start_IrisRecommendations", 0)
                .Dword(B.CU, B.Adv, "Start_RecoPersonalizedSites", 0)
                .Dword(B.CU, B.Adv, "Start_AccountNotifications", 0);

            yield return new B("tb.morepins", C, Opt, Restart.None, "6 Windows/22")
                .Title("Başlat'ta daha çok sabitlenmiş uygulama", "More pinned apps in Start", "Больше закреплённых приложений в «Пуске»")
                .What("Başlat menüsünün düzenini 'daha fazla sabitleme' yapar, önerilen alanı küçültür.", "Sets the Start layout to 'more pins' and shrinks the recommended area.", "Устанавливает макет «больше закреплённых» и уменьшает область рекомендаций.")
                .NoSide().Os(22621).Dword(B.CU, B.Adv, "Start_Layout", 1);

            yield return new B("tb.recentadded", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("'Son eklenen' uygulamaları gizle", "Hide recently added apps", "Скрыть недавно добавленные приложения")
                .What("Başlat menüsündeki 'Son eklenenler' listesini kaldırır.", "Removes the 'Recently added' list from Start.", "Убирает список «Недавно добавленные» из «Пуска».")
                .Side("Ayarlar'daki aynı seçenek kilitli görünür; Geri al kilidi kaldırır.", "The same option in Settings looks locked; Undo unlocks it.", "Тот же параметр в «Параметрах» будет заблокирован; «Отменить» снимет блокировку.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecentlyAddedApps", 1);

            yield return new B("tb.phone", C, Opt, Restart.None, "6 Windows/22")
                .Title("Başlat'taki telefon panelini kapat", "Turn off the phone panel in Start", "Отключить панель телефона в «Пуске»")
                .What("Başlat menüsünün yanındaki Telefon Bağlantısı panelini gizler.", "Hides the Phone Link panel next to Start.", "Скрывает панель «Связь с телефоном» рядом с «Пуском».")
                .NoSide().Os(22631)
                .Dword(B.CU, Cdv + @"Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 0)
                .Dword(B.CU, Cdv + "Start", "RightCompanionToggledOpen", 0);
        }

        private static IEnumerable<B> ExplorerItems()
        {
            const Category C = Category.Explorer;
            const string Exp = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
            const string Blocked = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";

            yield return new B("ex.extensions", C, Must, Restart.None, "6 Windows/22")
                .Title("Dosya uzantılarını göster", "Show file extensions", "Показывать расширения файлов")
                .What("'fatura.pdf.exe' gibi sahte dosyaları ayırt etmeni sağlar; .txt, .exe, .ps1 görünür.", "Helps you spot fake files such as 'invoice.pdf.exe'; .txt, .exe and .ps1 are visible.", "Помогает распознать поддельные файлы вроде «счёт.pdf.exe»; видны .txt, .exe, .ps1.")
                .Side("Ad değiştirirken uzantıyı silmemeye dikkat et.", "Take care not to delete the extension when renaming.", "При переименовании не удаляйте расширение.")
                .Dword(B.CU, B.Adv, "HideFileExt", 0);

            yield return new B("ex.hidden", C, Opt, Restart.None, New)
                .Title("Gizli dosyaları göster", "Show hidden files", "Показывать скрытые файлы")
                .What("AppData gibi gizli klasörler soluk simgeyle görünür. Korunan sistem dosyaları gizli kalır.", "Hidden folders such as AppData appear with a faded icon. Protected system files stay hidden.", "Скрытые папки, например AppData, видны бледным значком. Защищённые системные файлы остаются скрытыми.")
                .Side("Masaüstünde desktop.ini gibi dosyalar görünebilir.", "Files such as desktop.ini may appear on the desktop.", "На рабочем столе могут появиться файлы вроде desktop.ini.")
                .Dword(B.CU, B.Adv, "Hidden", 1);

            yield return new B("ex.thispc", C, Opt, Restart.None, "6 Windows/22")
                .Title("Dosya Gezgini'ni 'Bu Bilgisayar' ile aç", "Open File Explorer to This PC", "Открывать Проводник в «Этот компьютер»")
                .What("Win+E, Hızlı Erişim yerine sürücüleri gösterir.", "Win+E shows your drives instead of Quick Access.", "Win+E показывает диски вместо быстрого доступа.")
                .NoSide().Dword(B.CU, B.Adv, "LaunchTo", 1);

            yield return new B("ex.recent", C, Opt, Restart.None, "6 Windows/22")
                .Title("Son kullanılan dosya ve klasörleri gösterme", "Do not show recent files and folders", "Не показывать недавние файлы и папки")
                .What("Hızlı Erişim'deki sık kullanılan klasörleri, son dosyaları ve Office.com dosyalarını gizler.", "Hides frequent folders, recent files and Office.com files in Quick Access.", "Скрывает частые папки, недавние файлы и файлы Office.com в быстром доступе.")
                .Side("Son açtığın dosyaları buradan bulamazsın.", "You cannot find recently opened files there.", "Там нельзя будет найти недавно открытые файлы.")
                .Dword(B.CU, Exp, "ShowFrequent", 0)
                .Dword(B.CU, Exp, "ShowRecent", 0)
                .Dword(B.CU, Exp, "ShowCloudFilesInQuickAccess", 0);

            yield return new B("ex.fullpath", C, Opt, Restart.None, "6 Windows/22")
                .Title("Başlıkta tam yolu göster", "Show the full path in the title", "Показывать полный путь в заголовке")
                .What("Pencere başlığında klasörün tam yolu yazar.", "The window title shows the full folder path.", "В заголовке окна отображается полный путь к папке.")
                .NoSide().Dword(B.CU, Exp + @"\CabinetState", "FullPath", 1);

            yield return new B("ex.syncads", C, Must, Restart.None, "6 Windows/22")
                .Title("Dosya Gezgini'ndeki reklamları kapat", "Turn off ads in File Explorer", "Отключить рекламу в Проводнике")
                .What("OneDrive ve Microsoft 365 tanıtım bildirimlerini kapatır.", "Turns off OneDrive and Microsoft 365 promotions.", "Отключает рекламные уведомления OneDrive и Microsoft 365.")
                .Side("OneDrive'ın bazı eşitleme bildirimleri de gösterilmeyebilir.", "Some OneDrive sync notices may not be shown either.", "Некоторые уведомления синхронизации OneDrive тоже могут не показываться.")
                .Dword(B.CU, B.Adv, "ShowSyncProviderNotifications", 0);

            yield return new B("ex.classicmenu", C, Opt, Restart.SignOut, "6 Windows/4, 6 Windows/22")
                .Title("Klasik sağ tık menüsü", "Classic right-click menu", "Классическое контекстное меню")
                .What("Windows 11'de 'Daha fazla seçenek göster'e basmadan eski tam menüyü açar.", "Opens the full old menu on Windows 11 without 'Show more options'.", "Открывает полное старое меню Windows 11 без «Показать дополнительные параметры».")
                .Side("Yeni menüye özel bazı kısayollar görünmez.", "A few shortcuts that exist only in the new menu are not shown.", "Некоторые пункты, доступные только в новом меню, не видны.")
                .Os(22000).Text(B.CU, ClsId + @"{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", "");

            yield return new B("ex.menushare", C, Opt, Restart.SignOut, "6 Windows/4")
                .Title("Menüden paylaşım girişlerini kaldır", "Remove sharing entries from the menu", "Убрать пункты общего доступа из меню")
                .What("Sağ tıktaki 'Erişim ver', 'Paylaş' ve 'Cihaza yayınla' girişlerini gizler. Kayıtlar silinmez, engelleme listesine eklenir.",
                      "Hides 'Give access to', 'Share' and 'Cast to Device' from the right-click menu. Nothing is deleted, they are added to a block list.",
                      "Скрывает «Предоставить доступ», «Отправить» и «Передать на устройство». Ничего не удаляется, пункты вносятся в список блокировки.")
                .Side("Bu özelliklere yalnızca Ayarlar'dan veya uygulama içinden erişilir.", "These features remain available only in Settings or inside apps.", "Эти функции останутся доступны только в «Параметрах» или приложениях.")
                .Text(B.CU, Blocked, "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}", "")
                .Text(B.CU, Blocked, "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}", "")
                .Text(B.CU, Blocked, "{7AD84985-87B4-4a16-BE58-8B72A5B390F7}", "");

            yield return new B("ex.menurare", C, Opt, Restart.SignOut, "6 Windows/4")
                .Title("Menüden az kullanılan girişleri kaldır", "Remove rarely used menu entries", "Убрать редко используемые пункты меню")
                .What("'Kitaplığa ekle' ve 'Uyumluluk sorunlarını gider' girişlerini gizler.", "Hides 'Include in library' and 'Troubleshoot compatibility'.", "Скрывает «Добавить в библиотеку» и «Исправление проблем с совместимостью».")
                .NoSide()
                .Text(B.CU, Blocked, "{3dad6c5d-2167-4cae-9914-f99e41c12cfa}", "")
                .Text(B.CU, Blocked, "{1d27f844-3a1f-4410-85ac-14651078412d}", "");

            yield return new B("ex.menuversions", C, Opt, Restart.SignOut, "6 Windows/4")
                .Title("Menüden 'Önceki sürümleri geri yükle'yi kaldır", "Remove 'Restore previous versions'", "Убрать «Восстановить прежнюю версию»")
                .What("Sağ tık menüsündeki girişi gizler; geri yükleme noktaları çalışmaya devam eder.", "Hides the menu entry; restore points keep working.", "Скрывает пункт меню; точки восстановления продолжают работать.")
                .NoSide().Text(B.CU, Blocked, "{596AB062-B4D2-4215-9F74-E9109B0A8153}", "");

            yield return new B("ex.3dobjects", C, Opt, Restart.None, "6 Windows/22")
                .Title("'3B Nesneler' klasörünü gizle", "Hide the 3D Objects folder", "Скрыть папку «Объёмные объекты»")
                .What("Bu Bilgisayar'daki kısayolu kaldırır. Klasör ve içindekiler silinmez.", "Removes the shortcut from This PC. The folder and its content are not deleted.", "Убирает ярлык из «Этот компьютер». Папка и содержимое не удаляются.")
                .NoSide().Os(16299, 21999)
                .NoKey(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{0DB7E03F-FC29-4DC6-9020-FF41B59E513A}")
                .NoKey(B.LM, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{0DB7E03F-FC29-4DC6-9020-FF41B59E513A}");

            yield return new B("ex.gallery", C, Opt, Restart.None, "6 Windows/22")
                .Title("Gezgin'den Galeri'yi kaldır", "Remove Gallery from Explorer", "Убрать «Галерею» из Проводника")
                .What("Sol bölmedeki Galeri girişini gizler.", "Hides the Gallery entry in the left pane.", "Скрывает пункт «Галерея» в левой панели.")
                .NoSide().Os(22631).Dword(B.CU, ClsId + "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0);

            yield return new B("ex.home", C, Opt, Restart.None, "6 Windows/22")
                .Title("Gezgin'den Giriş'i kaldır", "Remove Home from Explorer", "Убрать «Главную» из Проводника")
                .What("Sol bölmedeki Giriş sayfasını gizler. 'Bu Bilgisayar ile aç' ayarıyla birlikte kullan.", "Hides the Home page in the left pane. Use it with 'Open File Explorer to This PC'.", "Скрывает «Главную» в левой панели. Используйте вместе с «Открывать в Этот компьютер».")
                .Side("Bazı Windows 11 sürümlerinde Giriş görünmeye devam edebilir.", "Home may stay visible in some Windows 11 versions.", "В некоторых версиях Windows 11 «Главная» может остаться.")
                .Os(22621).Dword(B.CU, ClsId + "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0);

            yield return new B("ex.network", C, Opt, Restart.None, "6 Windows/22")
                .Title("Sol bölmeden Ağ'ı kaldır", "Remove Network from the left pane", "Убрать «Сеть» из левой панели")
                .What("Dosya Gezgini'ndeki Ağ girişini gizler; ağ paylaşımları adresle açılmaya devam eder.", "Hides the Network entry; network shares still open by address.", "Скрывает пункт «Сеть»; сетевые папки открываются по адресу.")
                .NoSide().Dword(B.CU, ClsId + "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", "System.IsPinnedToNameSpaceTree", 0);

            yield return new B("ex.snap", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Pencere yaslama önerilerini kapat", "Turn off snap suggestions", "Отключить подсказки прикрепления окон")
                .What("Pencereyi kenara yaslayınca yanına ne koyacağını soran listeyi kapatır. Yaslama çalışmaya devam eder.", "Turns off the list asking what to place next to a snapped window. Snapping itself keeps working.", "Отключает список, предлагающий, что поставить рядом с окном. Само прикрепление работает.")
                .NoSide().Dword(B.CU, B.Adv, "SnapAssist", 0);

            yield return new B("ex.snapflyout", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Büyüt düğmesindeki düzen kutusunu kapat", "Turn off the snap layout box", "Отключить макеты на кнопке «Развернуть»")
                .What("Fareyi büyüt düğmesine getirince çıkan yerleşim kutusunu ve üstteki yaslama çubuğunu kapatır.", "Turns off the layout box on the maximise button and the snap bar at the top.", "Отключает окно макетов на кнопке «Развернуть» и панель прикрепления сверху.")
                .NoSide().Os(22000)
                .Dword(B.CU, B.Adv, "EnableSnapAssistFlyout", 0)
                .Dword(B.CU, B.Adv, "EnableSnapBar", 0);

            yield return new B("ex.shake", C, Opt, Restart.SignOut, New)
                .Title("Sallayınca küçültmeyi kapat", "Turn off shake to minimise", "Отключить сворачивание встряхиванием")
                .What("Pencereyi tutup sallayınca diğerlerinin küçülmesini engeller.", "Shaking a window no longer minimises the others.", "Встряхивание окна больше не сворачивает остальные.")
                .NoSide().Dword(B.CU, B.Adv, "DisallowShaking", 1);

            yield return new B("ex.alttab", C, Opt, Restart.None, "6 Windows/22")
                .Title("Alt+Tab'da yalnızca pencereler", "Only windows in Alt+Tab", "Только окна в Alt+Tab")
                .What("Tarayıcı sekmelerini Alt+Tab listesinden çıkarır.", "Removes browser tabs from the Alt+Tab list.", "Убирает вкладки браузера из списка Alt+Tab.")
                .NoSide().Os(19042).Dword(B.CU, B.Adv, "MultiTaskingAltTabFilter", 3);

            yield return new B("ex.autoplay", C, Must, Restart.None, "6 Windows/22")
                .Title("Otomatik Kullan'ı kapat", "Turn off AutoPlay", "Отключить автозапуск носителей")
                .What("USB bellek takınca hiçbir şey kendiliğinden açılmaz. Zararlı USB'lere karşı da daha güvenlidir.", "Nothing opens by itself when you plug in a USB drive. Also safer against malicious drives.", "При подключении USB ничего не открывается само. Это ещё и безопаснее.")
                .Side("Diski Dosya Gezgini'nden kendin açarsın.", "You open the drive yourself in File Explorer.", "Диск нужно открывать самостоятельно в Проводнике.")
                .Dword(B.CU, Exp + @"\AutoplayHandlers", "DisableAutoplay", 1);

            yield return new B("ex.printer", C, Opt, Restart.None, "6 Windows/22")
                .Title("Varsayılan yazıcıyı Windows değiştirmesin", "Do not let Windows change the default printer", "Не менять принтер по умолчанию автоматически")
                .What("Windows son kullanılan yazıcıyı kendiliğinden varsayılan yapmaz.", "Windows no longer makes the last used printer the default.", "Windows не назначает последний принтер основным.")
                .NoSide().Dword(B.CU, @"Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 1);

            yield return new B("ex.dragtray", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Üstteki paylaşım tepsisini kapat", "Turn off the drag-to-share tray", "Отключить панель «перетащить для отправки»")
                .What("Dosya sürüklerken ekranın üstünde çıkan paylaşım kutusunu kapatır.", "Turns off the share box that appears at the top while dragging a file.", "Отключает окно отправки, появляющееся сверху при перетаскивании файла.")
                .NoSide().Os(26100).Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\CDP", "DragTrayEnabled", 0);
        }
    }
}
