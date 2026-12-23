using System.Collections.Generic;
using System.Linq;
using Xyron.Core;

namespace Xyron.Catalog
{
    public static partial class Tweaks
    {
        private static IEnumerable<B> Privacy()
        {
            const Category C = Category.Privacy;
            const string Cdv = @"Software\Microsoft\Windows\CurrentVersion\";
            const string Cdm = Cdv + "ContentDeliveryManager";
            const string Consent = Cdv + @"CapabilityAccessManager\ConsentStore\";

            yield return new B("pv.ads", C, Must, Restart.SignOut, "6 Windows/22")
                .Title("Windows reklam ve önerilerini kapat", "Turn off Windows ads and suggestions", "Отключить рекламу и предложения Windows")
                .What("Başlat, kilit ekranı ve Ayarlar'daki önerileri ve kendiliğinden kurulan tanıtım uygulamalarını durdurur.", "Stops suggestions in Start, on the lock screen and in Settings, and promotional apps that install by themselves.", "Убирает предложения в «Пуске», на экране блокировки и в «Параметрах», а также самоустановку рекламных приложений.")
                .Side("Kilit ekranında ipucu yazıları çıkmaz; Windows Spotlight resimleri çalışır.", "No tips on the lock screen; Windows Spotlight pictures keep working.", "На экране блокировки нет подсказок; изображения Spotlight работают.")
                .Add(s => new[] { "OemPreInstalledAppsEnabled", "PreInstalledAppsEnabled", "PreInstalledAppsEverEnabled", "SilentInstalledAppsEnabled", "SoftLandingEnabled",
                    "SystemPaneSuggestionsEnabled", "RotatingLockScreenOverlayEnabled", "SubscribedContent-314563Enabled", "SubscribedContent-338387Enabled",
                    "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled",
                    "SubscribedContent-353696Enabled", "SubscribedContent-353698Enabled" }.Select(n => (Atom)B.RegOf(Hive.HKCU, Cdm, n, "D:0")))
                .Dword(B.CU, Cdv + @"Notifications\Settings\Windows.SystemToast.Suggested", "Enabled", 0);

            yield return new B("pv.finishsetup", C, Must, Restart.None, "6 Windows/22")
                .Title("'Cihazını kurmayı bitir' ekranını kapat", "Turn off 'finish setting up your device'", "Отключить «завершите настройку устройства»")
                .What("Güncellemelerden sonra çıkan Microsoft 365 ve OneDrive tanıtım ekranını kapatır.", "Turns off the Microsoft 365 and OneDrive promotion screen after updates.", "Отключает экран с рекламой Microsoft 365 и OneDrive после обновлений.")
                .NoSide()
                .Dword(B.CU, Cdv + "UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)
                .Dword(B.CU, Cdm, "SubscribedContent-310093Enabled", 0);

            yield return new B("pv.adid", C, Must, Restart.None, New)
                .Title("Reklam kimliğini kapat", "Turn off the advertising ID", "Отключить идентификатор рекламы")
                .What("Uygulamaların seni reklam için tanımasını sağlayan kimliği kapatır.", "Turns off the ID that lets apps recognise you for ads.", "Отключает идентификатор, по которому приложения узнают вас для рекламы.")
                .Side("Reklam sayısı azalmaz, yalnızca sana göre seçilmez.", "You do not see fewer ads, they are just not personalised.", "Рекламы не становится меньше, она просто не персонализирована.")
                .Dword(B.CU, Cdv + "AdvertisingInfo", "Enabled", 0);

            yield return new B("pv.telemetry", C, Must, Restart.Reboot, "6 Windows/22")
                .Title("Tanılama verisini en aza indir", "Minimise diagnostic data", "Минимизировать диагностические данные")
                .What("Enterprise, Education ve IoT/LTSC'de gönderimi kapatır (0). Home ve Pro 0'ı kabul etmediği için orada 'yalnızca gerekli' (1) ayarlanır.",
                      "Turns it off (0) on Enterprise, Education and IoT/LTSC. Home and Pro ignore 0, so they are set to 'required only' (1).",
                      "На Enterprise, Education и IoT/LTSC отправка отключается (0). Home и Pro игнорируют 0, поэтому там ставится «только обязательные» (1).")
                .Side("Windows Insider programına katılamazsın. Ayarlar'da 'kuruluşunuz yönetiyor' yazar.", "You cannot join the Windows Insider Program. Settings shows 'managed by your organization'.", "Нельзя вступить в программу Windows Insider. В «Параметрах» появится «управляется организацией».")
                .Add(s => new Atom[] { B.RegOf(Hive.HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", s.Os.IsEnterpriseClass ? "D:0" : "D:1") });

            yield return new B("pv.tailored", C, Must, Restart.None, "6 Windows/22")
                .Title("Kişiye özel deneyimleri kapat", "Turn off tailored experiences", "Отключить персонализированные возможности")
                .What("Microsoft'un tanılama verini kullanarak öneri ve reklam göstermesini kapatır.", "Stops Microsoft using your diagnostic data for tips and ads.", "Запрещает Microsoft использовать диагностические данные для советов и рекламы.")
                .NoSide().Dword(B.CU, Cdv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0);

            yield return new B("pv.feedback", C, Opt, Restart.None, "6 Windows/22")
                .Title("Geri bildirim sorularını kapat", "Turn off feedback prompts", "Отключить запросы отзывов")
                .What("Windows 'görüşünü paylaş' diye sormaz.", "Windows no longer asks for your feedback.", "Windows больше не просит оставить отзыв.")
                .NoSide()
                .Dword(B.CU, @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0)
                .Del(B.CU, @"Software\Microsoft\Siuf\Rules", "PeriodInNanoSeconds");

            yield return new B("pv.activity", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Etkinlik geçmişini kapat", "Turn off activity history", "Отключить журнал действий")
                .What("Açtığın uygulama ve dosyaların geçmişi toplanmaz ve Microsoft hesabına yüklenmez.", "The history of apps and files you open is not collected or uploaded to your Microsoft account.", "История открытых приложений и файлов не собирается и не отправляется в учётную запись.")
                .Side("Windows 10 Zaman Çizelgesi (Win+Tab) boş kalır.", "The Windows 10 Timeline (Win+Tab) stays empty.", "Временная шкала Windows 10 (Win+Tab) будет пустой.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0);

            yield return new B("pv.recall", C, Must, Restart.Reboot, "6 Windows/22")
                .Title("Recall ve ekran analizini kapat", "Turn off Recall and screen analysis", "Отключить Recall и анализ экрана")
                .What("Ekranının düzenli görüntüsünü alan Recall özelliğini ve Click to Do'yu ilkeyle kapatır.", "Turns off Recall, which regularly captures your screen, and Click to Do by policy.", "Политикой отключает Recall, который регулярно снимает экран, и Click to Do.")
                .Side("Recall ile geçmişte arama yapılamaz.", "You cannot search your past activity with Recall.", "Искать прошлые действия через Recall нельзя.")
                .Os(26100)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0)
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1);

            yield return new B("pv.appai", C, Opt, Restart.None, "6 Windows/22")
                .Title("Paint ve Not Defteri'nde yapay zekâyı kapat", "Turn off AI in Paint and Notepad", "Отключить ИИ в Paint и Блокноте")
                .What("Paint'teki resim üretme ve Not Defteri'ndeki yeniden yazma düğmelerini kaldırır.", "Removes image generation in Paint and rewriting in Notepad.", "Убирает создание изображений в Paint и переписывание в Блокноте.")
                .NoSide().Os(22631)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeFill", 1)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableCocreator", 1)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableImageCreator", 1)
                .Dword(B.LM, @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1);

            yield return new B("pv.typing", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Yazı ve kalem öğrenmesini kapat", "Turn off typing and inking learning", "Отключить изучение ввода")
                .What("Yazdıklarından kişisel sözlük oluşturulmasını ve yazma istatistiklerini kapatır.", "Stops building a personal dictionary from what you type, and typing statistics.", "Отключает создание личного словаря из ввода и статистику набора.")
                .Side("Dokunmatik klavye önerileri daha az isabetli olur.", "Touch keyboard suggestions become less accurate.", "Подсказки сенсорной клавиатуры станут менее точными.")
                .Dword(B.CU, @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1)
                .Dword(B.CU, @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1)
                .Dword(B.CU, @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0)
                .Dword(B.CU, @"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0)
                .Dword(B.CU, @"Software\Microsoft\input\Settings", "InsightsEnabled", 0);

            yield return new B("pv.speech", C, Opt, Restart.None, New)
                .Title("Çevrimiçi konuşma tanımayı kapat", "Turn off online speech recognition", "Отключить распознавание речи онлайн")
                .What("Ses kayıtlarının Microsoft'un çevrimiçi hizmetine gönderilmesini kapatır.", "Stops sending voice recordings to Microsoft's online service.", "Отключает отправку голоса в онлайн-службу Microsoft.")
                .Side("Win+H ile dikte çalışmayabilir.", "Dictation with Win+H may stop working.", "Диктовка по Win+H может не работать.")
                .Dword(B.CU, @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0);

            yield return new B("pv.voiceactivation", C, Opt, Restart.None, "6 Windows/22")
                .Title("Sesle uyandırmayı kapat", "Turn off voice activation", "Отключить голосовую активацию")
                .What("Uygulamalar anahtar sözcük için mikrofonu sürekli dinleyemez.", "Apps cannot keep listening to the microphone for a keyword.", "Приложения не могут постоянно слушать микрофон в ожидании ключевого слова.")
                .Side("Sesli asistanlar yalnızca düğmeyle açılır.", "Voice assistants open only with a button.", "Голосовые помощники запускаются только кнопкой.")
                .Dword(B.CU, @"Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\UserPreferenceForAllApps", "AgentActivationEnabled", 0);

            yield return new B("pv.language", C, Opt, Restart.None, "6 Windows/22")
                .Title("Dil listemi web sitelerine verme", "Do not share my language list with websites", "Не передавать сайтам список языков")
                .What("Siteler Windows dil listeni okuyarak içerik seçemez.", "Websites cannot read your Windows language list to pick content.", "Сайты не могут читать список языков Windows.")
                .NoSide().Dword(B.CU, @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1);

            yield return new B("pv.applaunch", C, Opt, Restart.None, "6 Windows/22")
                .Title("Uygulama açılışlarını takip etme", "Do not track app launches", "Не отслеживать запуск приложений")
                .What("Windows hangi uygulamayı ne sıklıkla açtığını saymaz.", "Windows does not count how often you open each app.", "Windows не считает, как часто вы открываете приложения.")
                .Side("Başlat'taki 'en çok kullanılan' listesi çalışmaz.", "The 'most used' list in Start stops working.", "Список «часто используемые» в «Пуске» не работает.")
                .Dword(B.CU, B.Adv, "Start_TrackProgs", 0);

            yield return new B("pv.recentdocs", C, Opt, Restart.None, "6 Windows/22")
                .Title("Son açılan belgeleri kaydetme", "Do not record recent documents", "Не запоминать недавние документы")
                .What("Başlat, atlama listeleri ve Dosya Gezgini son belgeleri göstermez.", "Start, jump lists and File Explorer do not show recent documents.", "«Пуск», списки переходов и Проводник не показывают недавние документы.")
                .Side("Görev çubuğunda sağ tıkla son dosyayı açma çalışmaz.", "You can no longer open recent files by right-clicking the taskbar.", "Нельзя открыть недавний файл правым щелчком на панели задач.")
                .Dword(B.CU, B.Adv, "Start_TrackDocs", 0);

            yield return new B("pv.searchhistory", C, Opt, Restart.None, "6 Windows/22")
                .Title("Arama geçmişi ve bulut aramasını kapat", "Turn off search history and cloud search", "Отключить историю и облачный поиск")
                .What("Aramalar cihazda saklanmaz; OneDrive ve Outlook içeriği Başlat aramasına karışmaz.", "Searches are not stored on the device; OneDrive and Outlook content is not mixed into Start search.", "Запросы не сохраняются; содержимое OneDrive и Outlook не попадает в поиск.")
                .NoSide()
                .Dword(B.CU, Cdv + "SearchSettings", "IsDeviceSearchHistoryEnabled", 0)
                .Dword(B.CU, Cdv + "SearchSettings", "IsMSACloudSearchEnabled", 0)
                .Dword(B.CU, Cdv + "SearchSettings", "IsAADCloudSearchEnabled", 0);

            yield return new B("pv.location", C, Opt, Restart.None, "6 Windows/22")
                .Title("Konum erişimini kapat", "Turn off location access", "Отключить доступ к местоположению")
                .What("Uygulamalar bu hesapta konumunu göremez.", "Apps cannot see your location on this account.", "Приложения не видят ваше местоположение в этой учётной записи.")
                .Side("Harita, hava durumu ve otomatik saat dilimi konumunu bulamaz.", "Maps, weather and automatic time zone cannot find you.", "Карты, погода и автоматический часовой пояс не определяют место.")
                .Text(B.CU, Consent + "location", "Value", "Deny");

            yield return new B("pv.appaccess", C, Opt, Restart.None, "6 Windows/22")
                .Title("Uygulamaların kişisel veri erişimini kapat", "Block app access to personal data", "Запретить приложениям доступ к личным данным")
                .What("Mağaza uygulamaları kişilerine, takvimine, e-postana, aramalarına, mesajlarına ve hesap bilgine erişemez. Kamera, mikrofon ve dosyalara dokunmaz.",
                      "Store apps cannot reach your contacts, calendar, email, calls, messages and account info. Camera, microphone and files are not touched.",
                      "Приложения Store не получают контакты, календарь, почту, звонки, сообщения и данные учётной записи. Камера, микрофон и файлы не затрагиваются.")
                .Side("Posta, Takvim ve Telefon Bağlantısı uygulamaları çalışmaz.", "The Mail, Calendar and Phone Link apps stop working.", "Приложения «Почта», «Календарь» и «Связь с телефоном» не работают.")
                .Add(s => new[] { "userAccountInformation", "contacts", "appointments", "phoneCall", "phoneCallHistory", "email", "userDataTasks", "chat", "appDiagnostics" }
                    .Select(n => (Atom)B.RegOf(Hive.HKCU, Consent + n, "Value", "S:Deny")));

            yield return new B("pv.crossdevice", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Cihazlar arası paylaşımı kapat", "Turn off sharing across devices", "Отключить обмен между устройствами")
                .What("Yakındaki cihazlarla paylaşım ve başka cihazda kaldığın yerden devam etme kapanır.", "Turns off nearby sharing and continuing on another device.", "Отключает обмен с ближайшими устройствами и продолжение работы на другом устройстве.")
                .Side("Yakında Paylaş çalışmaz.", "Nearby Sharing stops working.", "«Обмен с устройствами поблизости» не работает.")
                .Dword(B.CU, Cdv + "CDP", "RomeSdkChannelUserAuthzPolicy", 0)
                .Dword(B.CU, Cdv + "CDP", "CdpSessionUserAuthzPolicy", 0);

            yield return new B("pv.resume", C, Opt, Restart.None, "6 Windows/22")
                .Title("Telefondan devam etmeyi kapat (Resume)", "Turn off Resume from phone", "Отключить Resume с телефона")
                .What("Telefonda açtığın dosya veya uygulama için görev çubuğunda çıkan öneriyi kapatır.", "Turns off taskbar suggestions for files and apps you opened on your phone.", "Отключает предложения на панели задач для файлов и приложений с телефона.")
                .NoSide().Os(26100)
                .Dword(B.CU, Cdv + @"CrossDeviceResume\Configuration", "IsResumeAllowed", 0)
                .Dword(B.CU, Cdv + @"CrossDeviceResume\Configuration", "IsOneDriveResumeAllowed", 0);

            yield return new B("pv.cloudclipboard", C, Opt, Restart.None, New)
                .Title("Pano eşitlemesini kapat", "Turn off clipboard sync", "Отключить синхронизацию буфера обмена")
                .What("Kopyaladıkların buluta gönderilmez. Win+V geçmişi bu bilgisayarda çalışmaya devam eder.", "What you copy is not sent to the cloud. Win+V history keeps working on this PC.", "Скопированное не отправляется в облако. Журнал Win+V на этом ПК работает.")
                .Side("Panoyu diğer cihazlarınla paylaşamazsın.", "You cannot share the clipboard with your other devices.", "Нельзя делиться буфером с другими устройствами.")
                .Os(17763).Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0);

            yield return new B("pv.suggestedactions", C, Opt, Restart.None, "6 Windows/22")
                .Title("Kopyalama önerilerini kapat", "Turn off suggested actions", "Отключить предлагаемые действия")
                .What("Tarih veya telefon numarası kopyalayınca çıkan öneri çubuğunu kapatır.", "Turns off the bar that appears when you copy a date or phone number.", "Отключает панель при копировании даты или номера телефона.")
                .NoSide().Os(22621).Dword(B.CU, Cdv + @"SmartActionPlatform\SmartClipboard", "Disabled", 1);

            yield return new B("pv.settingsnotice", C, Opt, Restart.None, "6 Windows/22")
                .Title("Ayarlar'daki hesap bildirimlerini kapat", "Turn off account notices in Settings", "Отключить уведомления учётной записи в «Параметрах»")
                .What("Ayarlar uygulamasındaki 'yedekle', 'Microsoft 365 al' gibi uyarıları gizler.", "Hides notices such as 'back up' and 'get Microsoft 365' in Settings.", "Скрывает в «Параметрах» уведомления вроде «создайте копию» и «Microsoft 365».")
                .NoSide().Os(22621).Dword(B.CU, Cdv + @"SystemSettings\AccountNotifications", "EnableAccountNotifications", 0);

            yield return new B("pv.errorreport", C, Opt, Restart.None, "6 Windows/22")
                .Title("Hata raporlarını gönderme", "Do not send error reports", "Не отправлять отчёты об ошибках")
                .What("Bir program çökünce Microsoft'a rapor gönderilmez.", "No report is sent to Microsoft when a program crashes.", "При сбое программы отчёт в Microsoft не отправляется.")
                .Side("Çökmelerin çözüm önerileri gösterilmez, bazı çökme dökümleri oluşmaz.", "No suggested fixes for crashes, and some crash dumps are not created.", "Нет подсказок по устранению сбоев, часть дампов не создаётся.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", 1);

            yield return new B("pv.remoteassist", C, Must, Restart.None, "6 Windows/22")
                .Title("Uzaktan Yardım'ı kapat", "Turn off Remote Assistance", "Отключить удалённый помощник")
                .What("Davetle bilgisayarına bağlanma özelliğini kapatır. Kullanmıyorsan kapalı olması daha güvenlidir.", "Turns off connecting to your PC by invitation. Safer to keep off if you do not use it.", "Отключает подключение к ПК по приглашению. Безопаснее держать выключенным.")
                .Side("Eski 'Windows Uzaktan Yardım' ile destek alamazsın. Uzak Masaüstü etkilenmez.", "You cannot get help through the old 'Windows Remote Assistance'. Remote Desktop is not affected.", "Старый «Удалённый помощник» не работает. Удалённый рабочий стол не затронут.")
                .Dword(B.LM, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0);
        }

        private static IEnumerable<B> Input()
        {
            const Category C = Category.Input;
            const string Acc = @"Control Panel\Accessibility\";
            const string Mouse = @"Control Panel\Mouse";

            yield return new B("in.accel", C, Opt, Restart.SignOut, "6 Windows/11, 6 Windows/22")
                .Title("Fare ivmesini kapat", "Turn off mouse acceleration", "Отключить ускорение мыши")
                .What("'İşaretçi hassasiyetini artır' seçeneğini kapatır. Fare her zaman aynı mesafeye gider; nişan için tutarlıdır.", "Turns off 'Enhance pointer precision'. The mouse always moves the same distance, which is consistent for aiming.", "Отключает «Повышенную точность указателя». Мышь всегда проходит одно расстояние — стабильно для прицеливания.")
                .Side("Alışana kadar imleç yavaş veya hızlı gelebilir.", "The pointer may feel slow or fast until you get used to it.", "Первое время указатель может казаться медленным или быстрым.")
                .Text(B.CU, Mouse, "MouseSpeed", "0")
                .Text(B.CU, Mouse, "MouseThreshold1", "0")
                .Text(B.CU, Mouse, "MouseThreshold2", "0");

            yield return new B("in.linearcurve", C, Opt, Restart.SignOut, "7 Hardware/1, 6 Windows/22")
                .Title("Doğrusal fare eğrisi (1:1)", "Linear mouse curve (1:1)", "Линейная кривая мыши (1:1)")
                .What("İvmeyi zorla açan eski oyunlarda bile fare doğrusal davranır. Eğri, ekran ölçeğine göre hesaplanır.", "The mouse stays linear even in old games that force acceleration on. The curve is computed for your display scale.", "Мышь остаётся линейной даже в старых играх, которые включают ускорение. Кривая рассчитывается по масштабу экрана.")
                .Side("Ekran ölçeğini değiştirirsen yeniden uygula.", "Apply it again if you change the display scale.", "При изменении масштаба экрана примените заново.")
                .Add(s => Dynamic.LinearMouse(s));

            yield return new B("in.rawmouse", C, Opt, Restart.SignOut, "7 Hardware/2")
                .Title("Arka plandaki fare hız sınırını kaldır", "Remove the background mouse rate cap", "Снять ограничение частоты мыши в фоне")
                .What("Windows 11, arka plandaki pencerelere giden fare verisini sınırlar. Bu sınır kaldırılır.", "Windows 11 limits mouse data sent to background windows. This removes the limit.", "Windows 11 ограничивает данные мыши для фоновых окон. Ограничение снимается.")
                .Side("Yüksek Hz'li farelerde arka plan programları daha çok işlemci harcar.", "With high polling mice, background programs use more CPU.", "С мышами высокой частоты фоновые программы больше нагружают процессор.")
                .Os(22000).Dword(B.CU, Mouse, "RawMouseThrottleEnabled", 0);

            yield return new B("in.stickykeys", C, Must, Restart.SignOut, "6 Windows/22")
                .Title("Yapışkan Tuşlar kısayolunu kapat", "Turn off the Sticky Keys shortcut", "Отключить залипание клавиш по Shift")
                .What("Shift'e 5 kez basınca veya basılı tutunca çıkan uyarı oyundan çıkmana neden olmaz.", "Pressing Shift five times or holding it no longer opens a prompt that throws you out of a game.", "Пятикратное нажатие или удержание Shift больше не выбрасывает из игры.")
                .Side("Bu özellikleri kullanıyorsan Ayarlar > Erişilebilirlik'ten açman gerekir.", "If you use these features, turn them on in Settings > Accessibility.", "Если вы пользуетесь этими функциями, включайте их в «Специальных возможностях».")
                .Text(B.CU, Acc + "StickyKeys", "Flags", "506")
                .Text(B.CU, Acc + "Keyboard Response", "Flags", "122")
                .Text(B.CU, Acc + "ToggleKeys", "Flags", "58");

            yield return new B("in.repeat", C, Opt, Restart.SignOut, New)
                .Title("En hızlı tuş tekrarı", "Fastest key repeat", "Самый быстрый повтор клавиш")
                .What("Basılı tutulan tuş daha çabuk ve daha hızlı tekrarlanır.", "A held key starts repeating sooner and faster.", "Удерживаемая клавиша повторяется раньше и быстрее.")
                .NoSide()
                .Text(B.CU, @"Control Panel\Keyboard", "KeyboardDelay", "0")
                .Text(B.CU, @"Control Panel\Keyboard", "KeyboardSpeed", "31");

            yield return new B("in.numlock", C, Opt, Restart.SignOut, New)
                .Title("Oturum açınca Num Lock açık olsun", "Num Lock on after sign-in", "Num Lock включён после входа")
                .What("Oturum açtığında sayı tuşları hazır olur.", "The number pad is ready when you sign in.", "Цифровой блок готов сразу после входа.")
                .Side("Küçük dizüstü klavyelerinde bazı harfler sayıya dönebilir.", "On small laptop keyboards some letters can turn into numbers.", "На компактных клавиатурах часть букв может стать цифрами.")
                .Text(B.CU, @"Control Panel\Keyboard", "InitialKeyboardIndicators", "2");

            yield return new B("in.langhotkey", C, Opt, Restart.SignOut, "6 Windows/22")
                .Title("Alt+Shift ile dil değişimini kapat", "Turn off Alt+Shift language switching", "Отключить смену языка по Alt+Shift")
                .What("Oyunda yanlışlıkla klavye dili değişmez.", "The keyboard language no longer changes by accident during a game.", "Язык клавиатуры не меняется случайно во время игры.")
                .Side("Dili Win+Boşluk ile değiştirirsin.", "Use Win+Space to change the language.", "Меняйте язык через Win+Пробел.")
                .Text(B.CU, @"Keyboard Layout\Toggle", "Language Hotkey", "3")
                .Text(B.CU, @"Keyboard Layout\Toggle", "Hotkey", "3")
                .Text(B.CU, @"Keyboard Layout\Toggle", "Layout Hotkey", "3");

            yield return new B("in.winhotkeys", C, Opt, Restart.SignOut, "8 Advanced/16")
                .Title("Win+tuş kısayollarını kapat", "Turn off Win+key shortcuts", "Отключить сочетания с Win")
                .What("Win+D, Win+E gibi Dosya Gezgini kısayollarını kapatır. Win tuşu tek başına çalışır.", "Turns off Explorer shortcuts such as Win+D and Win+E. The Win key alone still works.", "Отключает сочетания Win+D, Win+E и другие. Сама клавиша Win работает.")
                .Side("Win+E, Win+R ve Win+D çalışmaz. Win+L çalışmaya devam edebilir.", "Win+E, Win+R and Win+D stop working. Win+L may keep working.", "Win+E, Win+R и Win+D не работают. Win+L может продолжать работать.")
                .Risk().Dword(B.CU, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoWinKeys", 1);

            yield return new B("in.nowinkey", C, Opt, Restart.Reboot, "8 Advanced/16")
                .Title("Windows tuşunu tamamen kapat", "Turn off the Windows key completely", "Полностью отключить клавишу Windows")
                .What("Sol ve sağ Win tuşu hiçbir şey yapmaz; oyunda masaüstüne düşmezsin. Var olan tuş atamaların korunur.", "Left and right Win keys do nothing, so you are not thrown to the desktop. Existing key remaps are kept.", "Левая и правая Win ничего не делают, вас не выбросит на рабочий стол. Существующие переназначения сохраняются.")
                .Side("Win+L dahil bütün Win kısayolları çalışmaz. Kilitlemek için Ctrl+Alt+Del kullan.", "All Win shortcuts, including Win+L, stop working. Use Ctrl+Alt+Del to lock.", "Не работают все сочетания с Win, включая Win+L. Для блокировки используйте Ctrl+Alt+Del.")
                .Risk().Add(s => Dynamic.NoWindowsKeys(s));
        }

        private static IEnumerable<B> Network()
        {
            const Category C = Category.Network;

            yield return new B("net.delivery", C, Must, Restart.None, "6 Windows/22")
                .Title("Güncellemeleri başkalarına yükleme", "Do not upload updates to other PCs", "Не раздавать обновления другим ПК")
                .What("Windows indirdiği güncellemeleri internetteki veya ağdaki başka bilgisayarlara göndermez. Sen güncelleme almaya devam edersin.",
                      "Windows does not send downloaded updates to other PCs on the internet or your network. You keep receiving updates.",
                      "Windows не раздаёт загруженные обновления другим ПК в интернете и локальной сети. Сами обновления вы получаете.")
                .Side("Evde çok bilgisayar varsa her biri güncellemeyi ayrı indirir.", "If you have several PCs, each one downloads updates separately.", "Если дома несколько ПК, каждый загружает обновления отдельно.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0);

            yield return new B("net.adapterpower", C, Opt, Restart.Reboot, "6 Windows/26")
                .Title("Ağ kartı güç tasarrufunu kapat", "Turn off network card power saving", "Отключить энергосбережение сетевой карты")
                .What("Energy Efficient Ethernet ve Green Ethernet gibi seçenekleri kapatır. Kısa kopmalara ve gecikme sıçramalarına iyi gelebilir. Sadece sürücünün sunduğu seçenekler değişir.",
                      "Turns off options such as Energy Efficient Ethernet and Green Ethernet. Can help with short dropouts and latency spikes. Only options your driver offers are changed.",
                      "Отключает Energy Efficient Ethernet, Green Ethernet и подобное. Может помочь при коротких обрывах и скачках задержки. Меняются только параметры, которые есть у драйвера.")
                .Side("Tüketim çok az artar. Dizüstünde Wi-Fi pili biraz daha hızlı bitirir.", "Power use rises very slightly. On laptops Wi-Fi drains the battery a bit faster.", "Потребление чуть выше. На ноутбуке Wi-Fi немного быстрее сажает батарею.")
                .Needs(Texts.NoDevice).Add(s => Dynamic.NetOptions(s, "*EEE", "AdvancedEEE", "EEELinkAdvertisement", "SipsEnabled", "ULPMode", "GigaLite", "EnableGreenEthernet", "PowerSavingMode"));

            yield return new B("net.wake", C, Opt, Restart.Reboot, "6 Windows/26")
                .Title("Ağdan uyandırmayı kapat", "Turn off Wake-on-LAN", "Отключить пробуждение по сети")
                .What("Ağ kartı bilgisayarı uykudan uyandıramaz.", "The network card cannot wake the PC from sleep.", "Сетевая карта не может будить ПК.")
                .Side("Bilgisayarı uzaktan açamazsın.", "You cannot start the PC remotely.", "ПК нельзя включить удалённо.")
                .Needs(Texts.NoDevice).Add(s => Dynamic.NetOptions(s, "*WakeOnMagicPacket", "*WakeOnPattern", "*ModernStandbyWoLMagicPacket", "S5WakeOnLan", "WakeOnLink"));

            yield return new B("net.preferipv4", C, Opt, Restart.Reboot, "6 Windows/27")
                .Title("IPv4'e öncelik ver", "Prefer IPv4", "Предпочитать IPv4")
                .What("IPv6'yı kapatmadan IPv4'ü önce dener. Microsoft'un önerdiği yöntem budur; IPv6'sı bozuk bağlantılarda site açılışını hızlandırır.",
                      "Tries IPv4 first without turning IPv6 off. This is the method Microsoft recommends; speeds up sites on connections with broken IPv6.",
                      "Сначала пробует IPv4, не отключая IPv6. Это рекомендуемый Microsoft способ; ускоряет открытие сайтов при неисправном IPv6.")
                .Side("IPv6'sı iyi çalışan bağlantılarda fark olmaz.", "No difference on connections where IPv6 works well.", "Если IPv6 работает нормально, разницы не будет.")
                .Dword(B.LM, @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents", 0x20);

            yield return new B("net.llmnr", C, Opt, Restart.Reboot, New)
                .Title("LLMNR ad çözümlemeyi kapat", "Turn off LLMNR name lookup", "Отключить разрешение имён LLMNR")
                .What("Yerel ağda isim soran eski protokolü kapatır. Ortak Wi-Fi'de parola çalma saldırılarını zorlaştırır.", "Turns off an old protocol that asks the local network for names. Makes password theft on shared Wi-Fi harder.", "Отключает старый протокол запроса имён в локальной сети. Затрудняет кражу паролей в общих Wi-Fi.")
                .Side("Çok eski ağ aygıtları adıyla bulunamayabilir.", "Very old network devices may not be found by name.", "Очень старые сетевые устройства могут не находиться по имени.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0);
        }

        private static IEnumerable<B> Updates()
        {
            const Category C = Category.Updates;
            System.Func<int, Tri> days = d => new Tri(d + " gün", d + " days", d + (d == 21 ? " день" : " дней"));

            yield return new B("up.pause", C, Opt, Restart.None, "3 Setup/12")
                .Title("Windows güncellemelerini geçici duraklat", "Pause Windows updates temporarily", "Временно приостановить обновления Windows")
                .What("Seçtiğin süre bitince güncellemeler kendiliğinden devam eder. Orijinal script 365 gün yazıyordu; burada en fazla 35 gün var.",
                      "Updates resume by themselves when the period ends. The original script wrote 365 days; here the limit is 35.",
                      "По истечении срока обновления возобновятся сами. Исходный скрипт ставил 365 дней; здесь максимум 35.")
                .Side("Bu sürede güvenlik düzeltmeleri de gelmez. Gerektiği kadar kısa tut.", "Security fixes do not arrive during this time either. Keep it as short as you can.", "В это время не приходят и исправления безопасности. Выбирайте минимальный срок.")
                .Risk().Options(0, days(7), days(14), days(21), days(28), days(35))
                .Add((s, choice) => Dynamic.PauseUpdates(s, 7 * (choice + 1)));

            yield return new B("up.drivers", C, Opt, Restart.None, "2 Refresh/5, 6 Windows/22")
                .Title("Windows sürücü güncellemesi yapmasın", "Do not get drivers from Windows Update", "Не получать драйверы через Центр обновления")
                .What("Windows Update, elle kurduğun ekran kartı veya ses sürücüsünün üzerine yazmaz. Güvenlik güncellemeleri gelmeye devam eder.",
                      "Windows Update does not overwrite graphics or audio drivers you installed yourself. Security updates keep coming.",
                      "Центр обновления не перезаписывает установленные вами драйверы. Обновления безопасности продолжают приходить.")
                .Side("Sürücüleri üreticinin sitesinden veya SupportAssist'ten kendin güncellemelisin.", "You have to update drivers yourself from the maker's site or SupportAssist.", "Драйверы нужно обновлять самому с сайта производителя или через SupportAssist.")
                .Dword(B.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0)
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork", 1);

            yield return new B("up.coinstallers", C, Opt, Restart.None, "yeni")
                .Title("Aygıt takılınca üretici programı kurulmasın", "Do not install vendor apps when a device is plugged in", "Не устанавливать программы производителя при подключении устройства")
                .What("Fare veya klavye takınca Windows'un üretici yazılımını kendiliğinden açmasını engeller. Sürücünün kendisi kurulmaya devam eder.",
                      "Stops Windows from starting the maker's software when you plug in a mouse or keyboard. The driver itself is still installed.",
                      "Windows не запускает программу производителя при подключении мыши или клавиатуры. Сам драйвер по-прежнему устанавливается.")
                .Side("Bazı aygıtların ek programını üreticinin sitesinden elle kurman gerekir.", "For some devices you have to install the extra software from the maker's site.", "Для некоторых устройств дополнительную программу придётся установить с сайта производителя.")
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers", 1);

            yield return new B("up.restartnotice", C, Must, Restart.None, New)
                .Title("Güncelleme yeniden başlatmasını önceden haber ver", "Tell me before an update restart", "Предупреждать о перезагрузке для обновления")
                .What("Windows, güncelleme için yeniden başlatmadan önce bildirim gösterir.", "Windows shows a notification before it restarts for an update.", "Windows показывает уведомление перед перезагрузкой для обновления.")
                .NoSide().Os(17763).Dword(B.LM, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "RestartNotificationsAllowed2", 1);

            yield return new B("up.store", C, Opt, Restart.None, "3 Setup/11, 6 Windows/22")
                .Title("Mağaza uygulamalarını kendiliğinden güncelleme", "Do not auto-update Store apps", "Не обновлять приложения Store автоматически")
                .What("Microsoft Store uygulamaları sen istemeden güncellenmez.", "Microsoft Store apps are not updated until you ask.", "Приложения Microsoft Store не обновляются без вашего запроса.")
                .Side("Uygulama hata ve güvenlik düzeltmelerini Mağaza'dan elle almalısın.", "You have to fetch app bug and security fixes from the Store yourself.", "Исправления приложений придётся получать в Store вручную.")
                .Dword(B.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate", "AutoDownload", 2);
        }

        private static IEnumerable<B> ServiceItems()
        {
            const Category C = Category.Services;
            const string Src = "8 Advanced/17 yerine";

            yield return new B("svc.telemetry", C, Opt, Restart.None, Src)
                .Title("Telemetri servisi (DiagTrack)", "Telemetry service (DiagTrack)", "Служба телеметрии (DiagTrack)")
                .What("Kullanım ve tanılama verisi gönderen servisi durdurur ve devre dışı bırakır.", "Stops and disables the service that sends usage and diagnostic data.", "Останавливает и отключает службу отправки данных об использовании и диагностике.")
                .Side("Xbox başarımları ve bazı kurumsal izleme araçları etkilenebilir.", "Xbox achievements and some corporate monitoring tools may be affected.", "Могут пострадать достижения Xbox и некоторые корпоративные средства мониторинга.")
                .Service(4, "DiagTrack");

            yield return new B("svc.maps", C, Opt, Restart.None, Src)
                .Title("Harita indirme servisi", "Downloaded maps service", "Служба скачанных карт")
                .What("Çevrimdışı haritaları yöneten servisi kapatır.", "Turns off the service that manages offline maps.", "Отключает службу офлайн-карт.")
                .Side("Haritalar uygulaması çevrimdışı çalışmaz.", "The Maps app does not work offline.", "Приложение «Карты» не работает офлайн.")
                .Service(4, "MapsBroker");

            yield return new B("svc.fax", C, Opt, Restart.None, Src)
                .Title("Faks servisi", "Fax service", "Служба факсов")
                .What("Faks göndermiyorsan gereksizdir.", "Not needed unless you send faxes.", "Не нужна, если вы не отправляете факсы.")
                .Side("Windows Faks ve Tarama ile faks gönderilemez.", "You cannot send faxes with Windows Fax and Scan.", "Нельзя отправлять факсы через «Факсы и сканирование».")
                .Service(4, "Fax");

            yield return new B("svc.retaildemo", C, Opt, Restart.None, Src)
                .Title("Mağaza demo servisi", "Retail demo service", "Служба розничной демонстрации")
                .What("Bilgisayar satan mağazalardaki tanıtım modu içindir.", "Only for the demo mode in shops that sell PCs.", "Нужна только для деморежима в магазинах.")
                .NoSide().Service(4, "RetailDemo");

            yield return new B("svc.xbox", C, Opt, Restart.None, Src)
                .Title("Xbox servisleri", "Xbox services", "Службы Xbox")
                .What("Xbox oturumu, bulut kaydı ve Xbox ağ servislerini kapatır. Game Pass veya Xbox uygulaması kullanmıyorsan düşün.", "Turns off Xbox sign-in, cloud saves and networking services. Consider it if you do not use Game Pass or the Xbox app.", "Отключает вход Xbox, облачные сохранения и сетевые службы. Подходит, если вы не пользуетесь Game Pass и приложением Xbox.")
                .Side("Game Pass, Minecraft (Microsoft hesabı), Forza gibi oyunlar açılmaz veya çevrimiçi olmaz.", "Game Pass, Minecraft (Microsoft account), Forza and similar games do not start or go online.", "Game Pass, Minecraft (учётная запись Microsoft), Forza и подобные игры не запустятся или не выйдут в сеть.")
                .Risk().Service(4, "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc");

            yield return new B("svc.spooler", C, Opt, Restart.None, Src)
                .Title("Yazdırma biriktiricisi", "Print spooler", "Диспетчер печати")
                .What("Yazıcın yoksa kapatmak hem bellek kazandırır hem de geçmişte çok açık çıkan bir servisi devreden çıkarır.", "If you have no printer, turning it off saves memory and removes a service with a history of vulnerabilities.", "Если принтера нет, отключение экономит память и убирает службу, в которой не раз находили уязвимости.")
                .Side("Yazdırma ve 'PDF olarak yazdır' çalışmaz.", "Printing and 'Print to PDF' stop working.", "Печать и «Печать в PDF» не работают.")
                .Risk().Service(4, "Spooler");

            yield return new B("svc.sysmain", C, Opt, Restart.None, Src)
                .Title("SysMain (Superfetch)", "SysMain (Superfetch)", "SysMain (Superfetch)")
                .What("Sık kullandığın programları önceden belleğe alan servisi kapatır. Disk %100 kullanımda takılıyorsa dene.", "Turns off the service that preloads programs you use often. Try it if the disk is stuck at 100%.", "Отключает службу предзагрузки часто используемых программ. Попробуйте, если диск постоянно загружен на 100%.")
                .Side("Programlar ilk açılışta yavaşlayabilir. Bellek sıkıştırma da kapanır. SSD'li bilgisayarda genelde açık kalmalı.", "Programs may open slower the first time. Memory compression is turned off too. Usually best left on with an SSD.", "Первый запуск программ может замедлиться. Сжатие памяти тоже отключается. С SSD обычно лучше оставить.")
                .Risk().Service(4, "SysMain");

            yield return new B("svc.search", C, Opt, Restart.None, Src)
                .Title("Arama dizini servisi", "Search indexing service", "Служба индексирования поиска")
                .What("Dosyaların arka planda dizinlenmesini durdurur. Eski ve yavaş disklerde rahatlatır.", "Stops background indexing of files. Helps on old, slow drives.", "Останавливает фоновое индексирование файлов. Помогает на старых медленных дисках.")
                .Side("Başlat ve Dosya Gezgini aramaları yavaşlar, Outlook araması çalışmayabilir.", "Search in Start and File Explorer gets slower; Outlook search may stop working.", "Поиск в «Пуске» и Проводнике замедлится, поиск Outlook может не работать.")
                .Risk().Service(4, "WSearch");
        }
    }
}
