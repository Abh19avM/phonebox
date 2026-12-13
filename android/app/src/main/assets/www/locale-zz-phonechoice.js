// PhoneBox interface translations for choosing the phone: device names, one entry per phone, the app version per phone and the missing-phone warning (#951). See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.conn.phoneMissing": "“Phone to use” is set to {phone}, which is not connected right now. While it is set, no other phone is set up or updated. Connect it, or choose “All connected devices”.",
      "s.conn.ignoredNow": "Ignored devices attached now: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "tr": {
    "strings": {
      "s.conn.phoneMissing": "“Kullanılacak telefon” olarak {phone} seçili, ancak şu anda bağlı değil. Bu seçim sürdükçe başka hiçbir telefon kurulmaz veya güncellenmez. Telefonu bağlayın ya da “Bağlı tüm cihazlar” seçeneğini seçin.",
      "s.conn.ignoredNow": "Şu anda bağlı olan yok sayılan cihazlar: {devices}",
      "s.phones.appVersion": "Uygulama {version}"
    }
  },
  "de": {
    "strings": {
      "s.conn.phoneMissing": "„Verwendetes Telefon“ ist auf {phone} gesetzt, das gerade nicht verbunden ist. Solange das so bleibt, wird kein anderes Telefon eingerichtet oder aktualisiert. Verbinden Sie es oder wählen Sie „Alle angeschlossenen Geräte“.",
      "s.conn.ignoredNow": "Jetzt angeschlossene ignorierte Geräte: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "fr": {
    "strings": {
      "s.conn.phoneMissing": "« Téléphone à utiliser » est réglé sur {phone}, qui n'est pas connecté pour le moment. Tant que ce réglage reste, aucun autre téléphone n'est configuré ni mis à jour. Connectez-le ou choisissez « Tous les appareils connectés ».",
      "s.conn.ignoredNow": "Appareils ignorés actuellement connectés : {devices}",
      "s.phones.appVersion": "Appli {version}"
    }
  },
  "es": {
    "strings": {
      "s.conn.phoneMissing": "«Teléfono a usar» está establecido en {phone}, que no está conectado ahora. Mientras tanto, no se configura ni se actualiza ningún otro teléfono. Conéctelo o elija «Todos los dispositivos conectados».",
      "s.conn.ignoredNow": "Dispositivos ignorados conectados ahora: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "it": {
    "strings": {
      "s.conn.phoneMissing": "«Telefono da usare» è impostato su {phone}, che al momento non è collegato. Finché resta così, nessun altro telefono viene configurato o aggiornato. Collegalo oppure scegli «Tutti i dispositivi collegati».",
      "s.conn.ignoredNow": "Dispositivi ignorati collegati ora: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "pt": {
    "strings": {
      "s.conn.phoneMissing": "«Telefone a usar» está definido como {phone}, que não está ligado neste momento. Enquanto assim estiver, nenhum outro telefone é configurado ou atualizado. Ligue-o ou escolha «Todos os dispositivos conectados».",
      "s.conn.ignoredNow": "Dispositivos ignorados ligados agora: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "pt-BR": {
    "strings": {
      "s.conn.phoneMissing": "“Telefone para usar” está definido como {phone}, que não está conectado agora. Enquanto estiver assim, nenhum outro telefone é configurado nem atualizado. Conecte-o ou escolha “Todos os dispositivos conectados”.",
      "s.conn.ignoredNow": "Dispositivos ignorados conectados agora: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "ro": {
    "strings": {
      "s.conn.phoneMissing": "„Telefonul folosit” este setat la {phone}, care nu este conectat acum. Cât timp rămâne așa, niciun alt telefon nu este configurat sau actualizat. Conectați-l sau alegeți „Toate dispozitivele conectate”.",
      "s.conn.ignoredNow": "Dispozitive ignorate conectate acum: {devices}",
      "s.phones.appVersion": "Aplicația {version}"
    }
  },
  "nl": {
    "strings": {
      "s.conn.phoneMissing": "‘Te gebruiken telefoon’ staat op {phone}, dat nu niet is aangesloten. Zolang dat zo blijft, wordt geen enkele andere telefoon ingesteld of bijgewerkt. Sluit hem aan of kies ‘Alle aangesloten apparaten’.",
      "s.conn.ignoredNow": "Nu aangesloten genegeerde apparaten: {devices}",
      "s.phones.appVersion": "App {version}"
    }
  },
  "pl": {
    "strings": {
      "s.conn.phoneMissing": "„Wybrany telefon” ma wartość {phone}, który nie jest teraz podłączony. Dopóki tak jest, żaden inny telefon nie jest konfigurowany ani aktualizowany. Podłącz go albo wybierz „Wszystkie podłączone urządzenia”.",
      "s.conn.ignoredNow": "Ignorowane urządzenia podłączone teraz: {devices}",
      "s.phones.appVersion": "Aplikacja {version}"
    }
  },
  "ru": {
    "strings": {
      "s.conn.phoneMissing": "Для параметра «Какой телефон использовать» выбран {phone}, но он сейчас не подключён. Пока выбор не изменён, никакой другой телефон не настраивается и не обновляется. Подключите его или выберите «Все подключённые устройства».",
      "s.conn.ignoredNow": "Игнорируемые устройства, подключённые сейчас: {devices}",
      "s.phones.appVersion": "Приложение {version}"
    }
  },
  "el": {
    "strings": {
      "s.conn.phoneMissing": "Το «Τηλέφωνο για τον πίνακα» έχει οριστεί σε {phone}, που δεν είναι συνδεδεμένο αυτή τη στιγμή. Όσο ισχύει αυτό, κανένα άλλο τηλέφωνο δεν ρυθμίζεται ούτε ενημερώνεται. Συνδέστε το ή επιλέξτε «Όλες οι συνδεδεμένες συσκευές».",
      "s.conn.ignoredNow": "Συσκευές που αγνοούνται και είναι συνδεδεμένες τώρα: {devices}",
      "s.phones.appVersion": "Εφαρμογή {version}"
    }
  },
  "vi": {
    "strings": {
      "s.conn.phoneMissing": "“Điện thoại sẽ dùng” đang đặt là {phone}, hiện không được kết nối. Khi còn đặt như vậy, không có điện thoại nào khác được thiết lập hoặc cập nhật. Hãy kết nối nó hoặc chọn “Tất cả thiết bị đã kết nối”.",
      "s.conn.ignoredNow": "Thiết bị bị bỏ qua đang kết nối: {devices}",
      "s.phones.appVersion": "Ứng dụng {version}"
    }
  },
  "zh": {
    "strings": {
      "s.conn.phoneMissing": "“使用的手机”已设为 {phone}，但它当前未连接。在此设置下，不会设置或更新其他手机。请连接该手机，或选择“所有连接的设备”。",
      "s.conn.ignoredNow": "当前已连接的被忽略设备：{devices}",
      "s.phones.appVersion": "应用 {version}"
    }
  },
  "ja": {
    "strings": {
      "s.conn.phoneMissing": "「使用する電話」が {phone} に設定されていますが、現在接続されていません。この設定の間は、他の電話のセットアップや更新は行われません。接続するか、「すべての接続されたデバイス」を選んでください。",
      "s.conn.ignoredNow": "現在接続中の無視するデバイス：{devices}",
      "s.phones.appVersion": "アプリ {version}"
    }
  },
  "ko": {
    "strings": {
      "s.conn.phoneMissing": "“사용할 전화”가 {phone}(으)로 설정되어 있지만 지금 연결되어 있지 않습니다. 이 설정이 유지되는 동안 다른 전화는 설정되거나 업데이트되지 않습니다. 연결하거나 “모든 연결된 장치”를 선택하세요.",
      "s.conn.ignoredNow": "현재 연결된 무시 기기: {devices}",
      "s.phones.appVersion": "앱 {version}"
    }
  },
  "id": {
    "strings": {
      "s.conn.phoneMissing": "“Telepon yang akan digunakan” diatur ke {phone}, yang saat ini tidak terhubung. Selama pengaturan ini berlaku, tidak ada telepon lain yang disiapkan atau diperbarui. Hubungkan telepon itu, atau pilih “Semua perangkat terhubung”.",
      "s.conn.ignoredNow": "Perangkat yang diabaikan dan sedang terhubung: {devices}",
      "s.phones.appVersion": "Aplikasi {version}"
    }
  },
  "th": {
    "strings": {
      "s.conn.phoneMissing": "“โทรศัพท์ที่จะใช้” ถูกตั้งเป็น {phone} ซึ่งไม่ได้เชื่อมต่ออยู่ในขณะนี้ ตราบใดที่ตั้งไว้เช่นนี้ จะไม่มีการตั้งค่าหรืออัปเดตโทรศัพท์เครื่องอื่น เชื่อมต่อเครื่องนั้น หรือเลือก “อุปกรณ์ที่เชื่อมต่อทั้งหมด”",
      "s.conn.ignoredNow": "อุปกรณ์ที่ละเว้นและเชื่อมต่ออยู่ตอนนี้: {devices}",
      "s.phones.appVersion": "แอป {version}"
    }
  },
  "uk": {
    "strings": {
      "s.conn.phoneMissing": "«Телефон, яким слід скористатися» вибрано {phone}, але він зараз не підключений. Поки так налаштовано, жоден інший телефон не налаштовується й не оновлюється. Підключіть його або виберіть «Всі з'єднані пристрої».",
      "s.conn.ignoredNow": "Ігноровані пристрої, підключені зараз: {devices}",
      "s.phones.appVersion": "Застосунок {version}"
    }
  },
  "hi": {
    "strings": {
      "s.conn.phoneMissing": "“उपयोग में फोन” {phone} पर सेट है, जो अभी कनेक्ट नहीं है। जब तक यह सेट है, कोई दूसरा फोन सेट अप या अपडेट नहीं किया जाएगा। उसे कनेक्ट करें या “सभी कनेक्टेड उपकरण” चुनें।",
      "s.conn.ignoredNow": "अभी कनेक्टेड अनदेखे उपकरण: {devices}",
      "s.phones.appVersion": "ऐप {version}"
    }
  },
  "cs": {
    "strings": {
      "s.conn.phoneMissing": "„Telefon k použití“ je nastaven na {phone}, který teď není připojen. Dokud to tak je, žádný jiný telefon se nenastavuje ani neaktualizuje. Připojte jej nebo vyberte „Všechna připojená zařízení“.",
      "s.conn.ignoredNow": "Ignorovaná zařízení připojená právě teď: {devices}",
      "s.phones.appVersion": "Aplikace {version}"
    }
  },
  "ar": {
    "strings": {
      "s.conn.phoneMissing": "«الهاتف المستخدم» مضبوط على {phone}، وهو غير متصل الآن. ما دام هذا الإعداد قائماً، لا يُعدّ أي هاتف آخر ولا يُحدَّث. صِله أو اختر «جميع الأجهزة الموصولة».",
      "s.conn.ignoredNow": "الأجهزة المتجاهلة الموصولة الآن: {devices}",
      "s.phones.appVersion": "التطبيق {version}"
    }
  },
  "zh-Hant": {
    "strings": {
      "s.conn.phoneMissing": "「使用的手機」已設為 {phone}，但它目前未連線。在此設定下，不會設定或更新其他手機。請連接該手機，或選擇「所有連接的設備」。",
      "s.conn.ignoredNow": "目前已連線的被忽略裝置：{devices}",
      "s.phones.appVersion": "應用程式 {version}"
    }
  },
  "fa": {
    "strings": {
      "s.conn.phoneMissing": "«گوشی مورد استفاده» روی {phone} تنظیم شده که اکنون متصل نیست. تا وقتی چنین است، هیچ گوشی دیگری راه‌اندازی یا به‌روزرسانی نمی‌شود. آن را وصل کنید یا «همه دستگاه‌های متصل» را انتخاب کنید.",
      "s.conn.ignoredNow": "دستگاه‌های نادیده‌گرفته‌شده‌ای که اکنون متصل‌اند: {devices}",
      "s.phones.appVersion": "برنامه {version}"
    }
  }
}));
