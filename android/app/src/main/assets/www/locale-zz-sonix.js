'use strict';
// PhoneBox interface translations for the AULA / AJAZZ keyboard batteries switch (Settings › General › Device
// batteries). See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.devBatteries.sonix": "Read AULA and AJAZZ keyboard batteries",
      "s.devBatteries.sonixHint": "Show AULA and AJAZZ wireless keyboards on the Device batteries widget (off by default). PhoneBox then asks their 2.4 GHz dongle for the battery level. Nothing is changed on the keyboard, and it answers only while it is switched to 2.4 GHz mode."
    }
  },
  "tr": {
    "strings": {
      "s.devBatteries.sonix": "AULA ve AJAZZ klavye pillerini oku",
      "s.devBatteries.sonixHint": "AULA ve AJAZZ kablosuz klavyeleri Cihaz pilleri widget'ında gösterir (varsayılan olarak kapalı). PhoneBox o zaman pil düzeyini 2,4 GHz alıcısından sorar. Klavyede hiçbir şey değiştirilmez ve yalnızca 2,4 GHz moduna geçmişken yanıt verir."
    }
  },
  "de": {
    "strings": {
      "s.devBatteries.sonix": "Batterien von AULA- und AJAZZ-Tastaturen auslesen",
      "s.devBatteries.sonixHint": "Zeigt kabellose AULA- und AJAZZ-Tastaturen im Widget „Gerätebatterien“ an (standardmäßig aus). PhoneBox fragt dann beim 2,4-GHz-Empfänger den Akkustand ab. An der Tastatur wird nichts geändert, und sie antwortet nur, solange sie auf 2,4 GHz gestellt ist."
    }
  },
  "fr": {
    "strings": {
      "s.devBatteries.sonix": "Lire les batteries des claviers AULA et AJAZZ",
      "s.devBatteries.sonixHint": "Affiche les claviers sans fil AULA et AJAZZ dans le widget « Batteries pour appareils » (désactivé par défaut). PhoneBox demande alors le niveau de batterie à leur récepteur 2,4 GHz. Rien n’est modifié sur le clavier, et il ne répond que lorsqu’il est en mode 2,4 GHz."
    }
  },
  "es": {
    "strings": {
      "s.devBatteries.sonix": "Leer las baterías de los teclados AULA y AJAZZ",
      "s.devBatteries.sonixHint": "Muestra los teclados inalámbricos AULA y AJAZZ en el widget Baterías de dispositivos (desactivado de forma predeterminada). PhoneBox pregunta entonces a su receptor de 2,4 GHz el nivel de batería. No se cambia nada en el teclado, y solo responde mientras está en modo 2,4 GHz."
    }
  },
  "it": {
    "strings": {
      "s.devBatteries.sonix": "Leggi le batterie delle tastiere AULA e AJAZZ",
      "s.devBatteries.sonixHint": "Mostra le tastiere wireless AULA e AJAZZ nel widget Batterie per dispositivi (disattivato per impostazione predefinita). PhoneBox chiede allora al ricevitore 2,4 GHz il livello della batteria. Nulla viene modificato sulla tastiera, e risponde solo quando è in modalità 2,4 GHz."
    }
  },
  "pt": {
    "strings": {
      "s.devBatteries.sonix": "Ler as baterias dos teclados AULA e AJAZZ",
      "s.devBatteries.sonixHint": "Mostra os teclados sem fios da AULA e da AJAZZ no widget Baterias do dispositivo (desativado por predefinição). O PhoneBox pede então ao recetor de 2,4 GHz o nível da bateria. Nada é alterado no teclado, e só responde quando está no modo 2,4 GHz."
    }
  },
  "pt-BR": {
    "strings": {
      "s.devBatteries.sonix": "Ler as baterias de teclados AULA e AJAZZ",
      "s.devBatteries.sonixHint": "Mostra os teclados sem fio da AULA e da AJAZZ no widget Baterias de dispositivos (desativado por padrão). O PhoneBox então consulta o receptor de 2,4 GHz sobre o nível da bateria. Nada é alterado no teclado, e ele só responde quando está no modo 2,4 GHz."
    }
  },
  "nl": {
    "strings": {
      "s.devBatteries.sonix": "Batterijen van AULA- en AJAZZ-toetsenborden uitlezen",
      "s.devBatteries.sonixHint": "Toont draadloze AULA- en AJAZZ-toetsenborden in de widget Batterijen voor apparaten (standaard uit). PhoneBox vraagt dan het batterijniveau op bij de 2,4GHz-ontvanger. Er wordt niets aan het toetsenbord gewijzigd, en het antwoordt alleen terwijl het op 2,4 GHz staat."
    }
  },
  "pl": {
    "strings": {
      "s.devBatteries.sonix": "Odczytuj baterie klawiatur AULA i AJAZZ",
      "s.devBatteries.sonixHint": "Pokazuje bezprzewodowe klawiatury AULA i AJAZZ w widżecie Baterie urządzeń (domyślnie wyłączone). PhoneBox pyta wtedy odbiornik 2,4 GHz o poziom baterii. Nic nie jest zmieniane w klawiaturze, a odpowiada ona tylko w trybie 2,4 GHz."
    }
  },
  "ru": {
    "strings": {
      "s.devBatteries.sonix": "Считывать заряд клавиатур AULA и AJAZZ",
      "s.devBatteries.sonixHint": "Показывает беспроводные клавиатуры AULA и AJAZZ в виджете «Заряд устройств» (по умолчанию выключено). Тогда PhoneBox запрашивает уровень заряда у 2,4 ГГц-приёмника. В клавиатуре ничего не меняется, и она отвечает только в режиме 2,4 ГГц."
    }
  },
  "el": {
    "strings": {
      "s.devBatteries.sonix": "Ανάγνωση μπαταριών πληκτρολογίων AULA και AJAZZ",
      "s.devBatteries.sonixHint": "Εμφανίζει ασύρματα πληκτρολόγια AULA και AJAZZ στο widget «Μπαταρίες συσκευών» (ανενεργό από προεπιλογή). Το PhoneBox ρωτά τότε τον δέκτη 2,4 GHz για τη στάθμη της μπαταρίας. Δεν αλλάζει τίποτα στο πληκτρολόγιο, και απαντά μόνο όσο είναι σε λειτουργία 2,4 GHz."
    }
  },
  "vi": {
    "strings": {
      "s.devBatteries.sonix": "Đọc pin của bàn phím AULA và AJAZZ",
      "s.devBatteries.sonixHint": "Hiển thị bàn phím không dây AULA và AJAZZ trên widget Pin thiết bị (tắt theo mặc định). Khi đó PhoneBox hỏi bộ thu 2,4 GHz về mức pin. Không có gì bị thay đổi trên bàn phím, và bàn phím chỉ trả lời khi ở chế độ 2,4 GHz."
    }
  },
  "zh": {
    "strings": {
      "s.devBatteries.sonix": "读取 AULA 和 AJAZZ 键盘电量",
      "s.devBatteries.sonixHint": "在“设备电池”小组件上显示 AULA 和 AJAZZ 无线键盘（默认关闭）。开启后，PhoneBox 会向它们的 2.4 GHz 接收器查询电量。键盘上不会更改任何内容，并且只有在切换到 2.4 GHz 模式时才会应答。"
    }
  },
  "ja": {
    "strings": {
      "s.devBatteries.sonix": "AULA と AJAZZ キーボードのバッテリーを読み取る",
      "s.devBatteries.sonixHint": "AULA と AJAZZ のワイヤレスキーボードを「デバイスバッテリー」ウィジェットに表示します（初期設定はオフ）。オンにすると、PhoneBox は 2.4 GHz ドングルにバッテリー残量を問い合わせます。キーボード側は何も変更されず、2.4 GHz モードのときだけ応答します。"
    }
  },
  "ko": {
    "strings": {
      "s.devBatteries.sonix": "AULA 및 AJAZZ 키보드 배터리 읽기",
      "s.devBatteries.sonixHint": "AULA 및 AJAZZ 무선 키보드를 장치 배터리 위젯에 표시합니다(기본값: 꺼짐). 켜면 PhoneBox가 2.4 GHz 수신기에 배터리 잔량을 묻습니다. 키보드에서는 아무것도 변경되지 않으며 2.4 GHz 모드에서만 응답합니다."
    }
  },
  "id": {
    "strings": {
      "s.devBatteries.sonix": "Baca baterai keyboard AULA dan AJAZZ",
      "s.devBatteries.sonixHint": "Menampilkan keyboard nirkabel AULA dan AJAZZ di widget Baterai perangkat (nonaktif secara default). PhoneBox lalu menanyakan level baterai ke penerima 2,4 GHz. Tidak ada yang diubah pada keyboard, dan keyboard hanya menjawab saat berada di mode 2,4 GHz."
    }
  },
  "th": {
    "strings": {
      "s.devBatteries.sonix": "อ่านแบตเตอรี่ของคีย์บอร์ด AULA และ AJAZZ",
      "s.devBatteries.sonixHint": "แสดงคีย์บอร์ดไร้สายของ AULA และ AJAZZ บนวิดเจ็ตแบตเตอรี่อุปกรณ์ (ปิดไว้เป็นค่าเริ่มต้น) เมื่อเปิด PhoneBox จะถามระดับแบตเตอรี่จากตัวรับสัญญาณ 2.4 GHz ไม่มีการเปลี่ยนแปลงใด ๆ บนคีย์บอร์ด และจะตอบกลับเฉพาะเมื่ออยู่ในโหมด 2.4 GHz"
    }
  },
  "uk": {
    "strings": {
      "s.devBatteries.sonix": "Зчитувати заряд клавіатур AULA та AJAZZ",
      "s.devBatteries.sonixHint": "Показує бездротові клавіатури AULA та AJAZZ у віджеті «Батареї пристроїв» (типово вимкнено). Тоді PhoneBox запитує рівень заряду в 2,4 ГГц-приймача. У клавіатурі нічого не змінюється, і вона відповідає лише в режимі 2,4 ГГц."
    }
  },
  "hi": {
    "strings": {
      "s.devBatteries.sonix": "AULA और AJAZZ कीबोर्ड की बैटरी पढ़ें",
      "s.devBatteries.sonixHint": "AULA और AJAZZ के वायरलेस कीबोर्ड को उपकरण बैटरी विजेट पर दिखाता है (डिफ़ॉल्ट रूप से बंद)। चालू होने पर PhoneBox उनके 2.4 GHz रिसीवर से बैटरी स्तर पूछता है। कीबोर्ड पर कुछ नहीं बदला जाता, और यह केवल 2.4 GHz मोड में ही जवाब देता है।"
    }
  },
  "cs": {
    "strings": {
      "s.devBatteries.sonix": "Číst baterie klávesnic AULA a AJAZZ",
      "s.devBatteries.sonixHint": "Zobrazuje bezdrátové klávesnice AULA a AJAZZ ve widgetu Baterie pro zařízení (ve výchozím stavu vypnuto). PhoneBox se pak ptá jejich 2,4GHz přijímače na stav baterie. Na klávesnici se nic nemění a odpovídá jen v režimu 2,4 GHz."
    }
  },
  "ro": {
    "strings": {
      "s.devBatteries.sonix": "Citește bateriile tastaturilor AULA și AJAZZ",
      "s.devBatteries.sonixHint": "Afișează tastaturile wireless AULA și AJAZZ în widgetul Bateriile dispozitivelor (dezactivat implicit). PhoneBox întreabă atunci receptorul de 2,4 GHz despre nivelul bateriei. Nimic nu se modifică pe tastatură, iar aceasta răspunde doar în modul 2,4 GHz."
    }
  },
  "ar": {
    "strings": {
      "s.devBatteries.sonix": "قراءة بطاريات لوحات مفاتيح AULA وAJAZZ",
      "s.devBatteries.sonixHint": "يعرض لوحات المفاتيح اللاسلكية من AULA وAJAZZ في عنصر واجهة بطاريات الأجهزة (متوقف افتراضيًا). عندئذٍ يسأل PhoneBox مستقبِل 2.4 غيغاهرتز عن مستوى البطارية. لا يتغير شيء في لوحة المفاتيح، وهي لا تجيب إلا ما دامت في وضع 2.4 غيغاهرتز."
    }
  },
  "fa": {
    "strings": {
      "s.devBatteries.sonix": "خواندن باتری صفحه‌کلیدهای AULA و AJAZZ",
      "s.devBatteries.sonixHint": "نمایش صفحه‌کلیدهای بی‌سیم AULA و AJAZZ در ویجت باتری دستگاه‌ها (به‌صورت پیش‌فرض خاموش). PhoneBox سطح باتری را از گیرنده ۲٫۴ گیگاهرتز می‌پرسد. چیزی روی صفحه‌کلید تغییر نمی‌کند و تنها در حالت ۲٫۴ گیگاهرتز پاسخ می‌دهد."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.devBatteries.sonix": "讀取 AULA 與 AJAZZ 鍵盤電量",
      "s.devBatteries.sonixHint": "在「電池」小工具上顯示 AULA 與 AJAZZ 無線鍵盤（預設關閉）。開啟後，PhoneBox 會向它們的 2.4 GHz 接收器查詢電量。鍵盤上不會有任何變更，而且只有在切換到 2.4 GHz 模式時才會回應。"
    }
  }
}));
