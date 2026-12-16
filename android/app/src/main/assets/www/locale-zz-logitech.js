'use strict';
// PhoneBox interface translations for the Logitech device batteries switch (Settings › General › Device batteries).
// See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.devBatteries.logitech": "Read Logitech device batteries",
      "s.devBatteries.logitechHint": "Show Logitech wireless mice, keyboards and headsets on the Device batteries widget (off by default). PhoneBox then asks their USB receiver, or the device on its cable, for the battery level and charging state. Nothing is changed on the device, and G HUB keeps working."
    }
  },
  "tr": {
    "strings": {
      "s.devBatteries.logitech": "Logitech cihaz pillerini oku",
      "s.devBatteries.logitechHint": "Logitech kablosuz farelerini, klavyelerini ve kulaklıklarını Cihaz pilleri widget'ında gösterir (varsayılan olarak kapalı). PhoneBox o zaman pil düzeyini ve şarj durumunu USB alıcısından veya kabloyla bağlı cihazdan sorar. Cihazda hiçbir şey değiştirilmez ve G HUB çalışmaya devam eder."
    }
  },
  "de": {
    "strings": {
      "s.devBatteries.logitech": "Akkus von Logitech-Geräten auslesen",
      "s.devBatteries.logitechHint": "Zeigt kabellose Logitech-Mäuse, -Tastaturen und -Headsets im Widget „Gerätebatterien“ an (standardmäßig aus). PhoneBox fragt dann beim USB-Empfänger oder beim per Kabel angeschlossenen Gerät den Akkustand und den Ladezustand ab. Am Gerät wird nichts geändert, und G HUB funktioniert weiter."
    }
  },
  "fr": {
    "strings": {
      "s.devBatteries.logitech": "Lire les batteries des appareils Logitech",
      "s.devBatteries.logitechHint": "Affiche les souris, claviers et casques sans fil Logitech dans le widget « Batteries pour appareils » (désactivé par défaut). PhoneBox demande alors le niveau de batterie et l’état de charge à leur récepteur USB, ou à l’appareil branché par son câble. Rien n’est modifié sur l’appareil et G HUB continue de fonctionner."
    }
  },
  "es": {
    "strings": {
      "s.devBatteries.logitech": "Leer las baterías de los dispositivos Logitech",
      "s.devBatteries.logitechHint": "Muestra los ratones, teclados y auriculares inalámbricos de Logitech en el widget Baterías de dispositivos (desactivado de forma predeterminada). PhoneBox pregunta entonces a su receptor USB, o al dispositivo conectado por cable, el nivel de batería y el estado de carga. No se cambia nada en el dispositivo y G HUB sigue funcionando."
    }
  },
  "it": {
    "strings": {
      "s.devBatteries.logitech": "Leggi le batterie dei dispositivi Logitech",
      "s.devBatteries.logitechHint": "Mostra mouse, tastiere e cuffie wireless Logitech nel widget Batterie per dispositivi (disattivato per impostazione predefinita). PhoneBox chiede allora al ricevitore USB, o al dispositivo collegato con il cavo, il livello della batteria e lo stato di carica. Nulla viene modificato sul dispositivo e G HUB continua a funzionare."
    }
  },
  "pt": {
    "strings": {
      "s.devBatteries.logitech": "Ler as baterias dos dispositivos Logitech",
      "s.devBatteries.logitechHint": "Mostra os ratos, teclados e auscultadores sem fios da Logitech no widget Baterias do dispositivo (desativado por predefinição). O PhoneBox pede então ao recetor USB, ou ao dispositivo ligado por cabo, o nível da bateria e o estado de carga. Nada é alterado no dispositivo e o G HUB continua a funcionar."
    }
  },
  "pt-BR": {
    "strings": {
      "s.devBatteries.logitech": "Ler as baterias de dispositivos Logitech",
      "s.devBatteries.logitechHint": "Mostra mouses, teclados e headsets sem fio da Logitech no widget Baterias de dispositivos (desativado por padrão). O PhoneBox então consulta o receptor USB, ou o dispositivo conectado pelo cabo, sobre o nível da bateria e o estado de carga. Nada é alterado no dispositivo, e o G HUB continua funcionando."
    }
  },
  "nl": {
    "strings": {
      "s.devBatteries.logitech": "Batterijen van Logitech-apparaten uitlezen",
      "s.devBatteries.logitechHint": "Toont draadloze Logitech-muizen, -toetsenborden en -headsets in de widget Batterijen voor apparaten (standaard uit). PhoneBox vraagt dan het batterijniveau en de laadstatus op bij de USB-ontvanger, of bij het apparaat aan de kabel. Er wordt niets aan het apparaat gewijzigd en G HUB blijft werken."
    }
  },
  "pl": {
    "strings": {
      "s.devBatteries.logitech": "Odczytuj baterie urządzeń Logitech",
      "s.devBatteries.logitechHint": "Pokazuje bezprzewodowe myszy, klawiatury i słuchawki Logitech w widżecie Baterie urządzeń (domyślnie wyłączone). PhoneBox pyta wtedy odbiornik USB lub urządzenie podłączone kablem o poziom baterii i stan ładowania. Nic nie jest zmieniane w urządzeniu, a G HUB działa dalej."
    }
  },
  "ru": {
    "strings": {
      "s.devBatteries.logitech": "Считывать заряд устройств Logitech",
      "s.devBatteries.logitechHint": "Показывает беспроводные мыши, клавиатуры и гарнитуры Logitech в виджете «Заряд устройств» (по умолчанию выключено). Тогда PhoneBox запрашивает уровень заряда и состояние зарядки у USB-приёмника или у устройства, подключённого кабелем. В устройстве ничего не меняется, а G HUB продолжает работать."
    }
  },
  "el": {
    "strings": {
      "s.devBatteries.logitech": "Ανάγνωση μπαταριών συσκευών Logitech",
      "s.devBatteries.logitechHint": "Εμφανίζει ασύρματα ποντίκια, πληκτρολόγια και ακουστικά Logitech στο widget «Μπαταρίες συσκευών» (ανενεργό από προεπιλογή). Το PhoneBox ρωτά τότε τον δέκτη USB, ή τη συσκευή που είναι συνδεδεμένη με καλώδιο, για τη στάθμη της μπαταρίας και την κατάσταση φόρτισης. Δεν αλλάζει τίποτα στη συσκευή και το G HUB συνεχίζει να λειτουργεί."
    }
  },
  "vi": {
    "strings": {
      "s.devBatteries.logitech": "Đọc pin của thiết bị Logitech",
      "s.devBatteries.logitechHint": "Hiển thị chuột, bàn phím và tai nghe không dây Logitech trên widget Pin thiết bị (tắt theo mặc định). Khi đó PhoneBox hỏi bộ thu USB, hoặc thiết bị đang cắm dây, về mức pin và trạng thái sạc. Không có gì bị thay đổi trên thiết bị và G HUB vẫn hoạt động."
    }
  },
  "zh": {
    "strings": {
      "s.devBatteries.logitech": "读取 Logitech 设备电量",
      "s.devBatteries.logitechHint": "在“设备电池”小组件上显示 Logitech 无线鼠标、键盘和耳机（默认关闭）。开启后，PhoneBox 会向它们的 USB 接收器或通过线缆连接的设备查询电量和充电状态。不会更改设备上的任何内容，G HUB 照常工作。"
    }
  },
  "ja": {
    "strings": {
      "s.devBatteries.logitech": "Logitech デバイスのバッテリーを読み取る",
      "s.devBatteries.logitechHint": "Logitech のワイヤレスマウス、キーボード、ヘッドセットを「デバイスバッテリー」ウィジェットに表示します（初期設定はオフ）。オンにすると、PhoneBox は USB レシーバー、またはケーブル接続中のデバイスにバッテリー残量と充電状態を問い合わせます。デバイス側は何も変更されず、G HUB もそのまま使えます。"
    }
  },
  "ko": {
    "strings": {
      "s.devBatteries.logitech": "Logitech 장치 배터리 읽기",
      "s.devBatteries.logitechHint": "Logitech 무선 마우스, 키보드, 헤드셋을 장치 배터리 위젯에 표시합니다(기본값: 꺼짐). 켜면 PhoneBox가 USB 수신기 또는 케이블로 연결된 장치에 배터리 잔량과 충전 상태를 묻습니다. 장치에서는 아무것도 변경되지 않으며 G HUB도 계속 작동합니다."
    }
  },
  "id": {
    "strings": {
      "s.devBatteries.logitech": "Baca baterai perangkat Logitech",
      "s.devBatteries.logitechHint": "Menampilkan mouse, keyboard, dan headset nirkabel Logitech di widget Baterai perangkat (nonaktif secara default). PhoneBox lalu menanyakan level baterai dan status pengisian ke penerima USB, atau ke perangkat yang tersambung dengan kabel. Tidak ada yang diubah pada perangkat, dan G HUB tetap berfungsi."
    }
  },
  "th": {
    "strings": {
      "s.devBatteries.logitech": "อ่านแบตเตอรี่ของอุปกรณ์ Logitech",
      "s.devBatteries.logitechHint": "แสดงเมาส์ คีย์บอร์ด และชุดหูฟังไร้สายของ Logitech บนวิดเจ็ตแบตเตอรี่อุปกรณ์ (ปิดไว้เป็นค่าเริ่มต้น) เมื่อเปิด PhoneBox จะถามระดับแบตเตอรี่และสถานะการชาร์จจากตัวรับ USB หรือจากอุปกรณ์ที่เสียบสายอยู่ ไม่มีการเปลี่ยนแปลงใด ๆ บนอุปกรณ์ และ G HUB ยังทำงานตามปกติ"
    }
  },
  "uk": {
    "strings": {
      "s.devBatteries.logitech": "Зчитувати заряд пристроїв Logitech",
      "s.devBatteries.logitechHint": "Показує бездротові миші, клавіатури та гарнітури Logitech у віджеті «Батареї пристроїв» (типово вимкнено). Тоді PhoneBox запитує рівень заряду й стан заряджання в USB-приймача або в пристрою, підключеного кабелем. У пристрої нічого не змінюється, а G HUB продовжує працювати."
    }
  },
  "hi": {
    "strings": {
      "s.devBatteries.logitech": "Logitech उपकरणों की बैटरी पढ़ें",
      "s.devBatteries.logitechHint": "Logitech के वायरलेस माउस, कीबोर्ड और हेडसेट को उपकरण बैटरी विजेट पर दिखाता है (डिफ़ॉल्ट रूप से बंद)। चालू होने पर PhoneBox उनके USB रिसीवर से, या केबल से जुड़े उपकरण से, बैटरी स्तर और चार्जिंग स्थिति पूछता है। उपकरण पर कुछ नहीं बदला जाता और G HUB काम करता रहता है।"
    }
  },
  "cs": {
    "strings": {
      "s.devBatteries.logitech": "Číst baterie zařízení Logitech",
      "s.devBatteries.logitechHint": "Zobrazuje bezdrátové myši, klávesnice a sluchátka Logitech ve widgetu Baterie pro zařízení (ve výchozím stavu vypnuto). PhoneBox se pak ptá jejich USB přijímače, nebo zařízení připojeného kabelem, na stav baterie a nabíjení. Na zařízení se nic nemění a G HUB funguje dál."
    }
  },
  "ro": {
    "strings": {
      "s.devBatteries.logitech": "Citește bateriile dispozitivelor Logitech",
      "s.devBatteries.logitechHint": "Afișează mouse-urile, tastaturile și căștile wireless Logitech în widgetul Bateriile dispozitivelor (dezactivat implicit). PhoneBox întreabă atunci receptorul USB sau dispozitivul conectat prin cablu despre nivelul bateriei și starea de încărcare. Nimic nu se modifică pe dispozitiv, iar G HUB funcționează în continuare."
    }
  },
  "ar": {
    "strings": {
      "s.devBatteries.logitech": "قراءة بطاريات أجهزة Logitech",
      "s.devBatteries.logitechHint": "يعرض الفأرات ولوحات المفاتيح وسماعات الرأس اللاسلكية من Logitech في عنصر واجهة بطاريات الأجهزة (متوقف افتراضيًا). عندئذٍ يسأل PhoneBox مستقبِل USB، أو الجهاز الموصول بكابله، عن مستوى البطارية وحالة الشحن. لا يتغير شيء في الجهاز، ويستمر G HUB في العمل."
    }
  },
  "fa": {
    "strings": {
      "s.devBatteries.logitech": "خواندن باتری دستگاه‌های Logitech",
      "s.devBatteries.logitechHint": "نمایش ماوس‌ها، صفحه‌کلیدها و هدست‌های بی‌سیم Logitech در ویجت باتری دستگاه‌ها (به‌صورت پیش‌فرض خاموش). PhoneBox سطح باتری و وضعیت شارژ را از گیرنده USB یا کابل دستگاه می‌پرسد. چیزی روی دستگاه تغییر نمی‌کند و G HUB به کارش ادامه می‌دهد."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.devBatteries.logitech": "讀取 Logitech 裝置電量",
      "s.devBatteries.logitechHint": "在「電池」小工具上顯示 Logitech 無線滑鼠、鍵盤和耳機（預設關閉）。開啟後，PhoneBox 會向它們的 USB 接收器或以線材連接的裝置查詢電量與充電狀態。裝置上不會有任何變更，G HUB 照常運作。"
    }
  }
}));
