// PhoneBox interface translations for safe graphics (the Graphics button in the page overview). See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge, like the other late packs (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "panel.graphics": "Graphics",
      "panel.graphicsAuto": "Automatic",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Safe",
      "panel.graphicsAutoSafe": "Automatic (safe now)",
      "panel.graphicsHint": "Safe graphics turn off blur, glass and filter effects and draw in software, for phones whose graphics driver crashes the app. Automatic turns them on after two crashes within 15 minutes and keeps them on. Hardware never switches. Tap to change."
    }
  },
  "tr": {
    "strings": {
      "panel.graphics": "Grafikler",
      "panel.graphicsAuto": "Otomatik",
      "panel.graphicsHardware": "Donanım",
      "panel.graphicsSafe": "Güvenli",
      "panel.graphicsAutoSafe": "Otomatik (şu an güvenli)",
      "panel.graphicsHint": "Güvenli grafikler, grafik sürücüsü uygulamayı çökerten telefonlar için bulanıklık, cam ve filtre efektlerini kapatır ve ekranı yazılımla çizer. Otomatik, 15 dakika içinde iki çökmeden sonra bunu açar ve açık tutar. Donanım hiç geçiş yapmaz. Değiştirmek için dokunun."
    }
  },
  "de": {
    "strings": {
      "panel.graphics": "Grafik",
      "panel.graphicsAuto": "Automatisch",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Sicher",
      "panel.graphicsAutoSafe": "Automatisch (jetzt sicher)",
      "panel.graphicsHint": "Sichere Grafik schaltet Unschärfe-, Glas- und Filtereffekte ab und zeichnet per Software, für Telefone, deren Grafiktreiber die App abstürzen lässt. Automatisch schaltet sie nach zwei Abstürzen innerhalb von 15 Minuten ein und lässt sie an. Hardware schaltet nie um. Zum Ändern tippen."
    }
  },
  "fr": {
    "strings": {
      "panel.graphics": "Graphismes",
      "panel.graphicsAuto": "Automatique",
      "panel.graphicsHardware": "Matériel",
      "panel.graphicsSafe": "Sûr",
      "panel.graphicsAutoSafe": "Automatique (sûr actuellement)",
      "panel.graphicsHint": "Le mode sûr désactive le flou, le verre et les filtres et dessine par logiciel, pour les téléphones dont le pilote graphique fait planter l'appli. Automatique l'active après deux plantages en 15 minutes et le garde. Matériel ne bascule jamais. Touchez pour changer."
    }
  },
  "es": {
    "strings": {
      "panel.graphics": "Gráficos",
      "panel.graphicsAuto": "Automático",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Seguro",
      "panel.graphicsAutoSafe": "Automático (seguro ahora)",
      "panel.graphicsHint": "Los gráficos seguros desactivan el desenfoque, el cristal y los filtros y dibujan por software, para teléfonos cuyo controlador gráfico cierra la app. Automático los activa tras dos cierres en 15 minutos y los mantiene. Hardware nunca cambia. Toca para cambiar."
    }
  },
  "it": {
    "strings": {
      "panel.graphics": "Grafica",
      "panel.graphicsAuto": "Automatica",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Sicura",
      "panel.graphicsAutoSafe": "Automatica (sicura ora)",
      "panel.graphicsHint": "La grafica sicura disattiva sfocatura, vetro e filtri e disegna via software, per i telefoni il cui driver grafico fa chiudere l'app. Automatica la attiva dopo due chiusure in 15 minuti e la mantiene. Hardware non cambia mai. Tocca per cambiare."
    }
  },
  "pt": {
    "strings": {
      "panel.graphics": "Gráficos",
      "panel.graphicsAuto": "Automático",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Seguro",
      "panel.graphicsAutoSafe": "Automático (seguro agora)",
      "panel.graphicsHint": "Os gráficos seguros desativam o desfoque, o vidro e os filtros e desenham por software, para telemóveis cujo controlador gráfico faz a app falhar. O automático ativa-os após duas falhas em 15 minutos e mantém-nos. O hardware nunca muda. Toque para alterar."
    }
  },
  "pt-BR": {
    "strings": {
      "panel.graphics": "Gráficos",
      "panel.graphicsAuto": "Automático",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Seguro",
      "panel.graphicsAutoSafe": "Automático (seguro agora)",
      "panel.graphicsHint": "Os gráficos seguros desativam o desfoque, o vidro e os filtros e desenham por software, para celulares cujo driver gráfico faz o app travar. O automático os ativa após duas falhas em 15 minutos e os mantém. O hardware nunca muda. Toque para alterar."
    }
  },
  "ro": {
    "strings": {
      "panel.graphics": "Grafică",
      "panel.graphicsAuto": "Automat",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Sigur",
      "panel.graphicsAutoSafe": "Automat (acum sigur)",
      "panel.graphicsHint": "Grafica sigură oprește estomparea, sticla și filtrele și desenează prin software, pentru telefoanele al căror driver grafic oprește aplicația. Automat o pornește după două opriri în 15 minute și o păstrează. Hardware nu comută niciodată. Atinge pentru a schimba."
    }
  },
  "nl": {
    "strings": {
      "panel.graphics": "Graphics",
      "panel.graphicsAuto": "Automatisch",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Veilig",
      "panel.graphicsAutoSafe": "Automatisch (nu veilig)",
      "panel.graphicsHint": "Veilige graphics schakelen vervaging, glas- en filtereffecten uit en tekenen via software, voor telefoons waarvan de grafische driver de app laat crashen. Automatisch zet ze aan na twee crashes binnen 15 minuten en houdt ze aan. Hardware schakelt nooit. Tik om te wijzigen."
    }
  },
  "pl": {
    "strings": {
      "panel.graphics": "Grafika",
      "panel.graphicsAuto": "Automatycznie",
      "panel.graphicsHardware": "Sprzętowa",
      "panel.graphicsSafe": "Bezpieczna",
      "panel.graphicsAutoSafe": "Automatycznie (teraz bezpieczna)",
      "panel.graphicsHint": "Bezpieczna grafika wyłącza rozmycie, efekt szkła i filtry oraz rysuje programowo, dla telefonów, w których sterownik grafiki zawiesza aplikację. Automatycznie włącza ją po dwóch awariach w ciągu 15 minut i zostawia włączoną. Sprzętowa nigdy się nie przełącza. Dotknij, aby zmienić."
    }
  },
  "ru": {
    "strings": {
      "panel.graphics": "Графика",
      "panel.graphicsAuto": "Автоматически",
      "panel.graphicsHardware": "Аппаратная",
      "panel.graphicsSafe": "Безопасная",
      "panel.graphicsAutoSafe": "Автоматически (сейчас безопасная)",
      "panel.graphicsHint": "Безопасная графика отключает размытие, эффекты стекла и фильтры и рисует программно, для телефонов, у которых графический драйвер приводит к вылетам приложения. Автоматически включает её после двух вылетов за 15 минут и оставляет включённой. Аппаратная никогда не переключается. Нажмите, чтобы изменить."
    }
  },
  "el": {
    "strings": {
      "panel.graphics": "Γραφικά",
      "panel.graphicsAuto": "Αυτόματα",
      "panel.graphicsHardware": "Υλικό",
      "panel.graphicsSafe": "Ασφαλή",
      "panel.graphicsAutoSafe": "Αυτόματα (τώρα ασφαλή)",
      "panel.graphicsHint": "Τα ασφαλή γραφικά απενεργοποιούν τη θόλωση, το γυαλί και τα φίλτρα και σχεδιάζουν με λογισμικό, για τηλέφωνα των οποίων το πρόγραμμα οδήγησης γραφικών κλείνει την εφαρμογή. Το Αυτόματα τα ενεργοποιεί μετά από δύο κρασαρίσματα μέσα σε 15 λεπτά και τα κρατά ενεργά. Το Υλικό δεν αλλάζει ποτέ. Πατήστε για αλλαγή."
    }
  },
  "vi": {
    "strings": {
      "panel.graphics": "Đồ họa",
      "panel.graphicsAuto": "Tự động",
      "panel.graphicsHardware": "Phần cứng",
      "panel.graphicsSafe": "An toàn",
      "panel.graphicsAutoSafe": "Tự động (đang an toàn)",
      "panel.graphicsHint": "Đồ họa an toàn tắt hiệu ứng làm mờ, kính và bộ lọc, đồng thời vẽ bằng phần mềm, dành cho điện thoại có trình điều khiển đồ họa làm ứng dụng bị sập. Chế độ Tự động bật nó sau hai lần sập trong 15 phút và giữ nguyên. Phần cứng không bao giờ chuyển. Chạm để đổi."
    }
  },
  "zh": {
    "strings": {
      "panel.graphics": "图形",
      "panel.graphicsAuto": "自动",
      "panel.graphicsHardware": "硬件",
      "panel.graphicsSafe": "安全",
      "panel.graphicsAutoSafe": "自动（当前为安全）",
      "panel.graphicsHint": "安全图形会关闭模糊、玻璃和滤镜效果，并改用软件绘制，适用于图形驱动程序会导致应用崩溃的手机。“自动”会在 15 分钟内崩溃两次后开启它并一直保持。“硬件”从不切换。点按可更改。"
    }
  },
  "ja": {
    "strings": {
      "panel.graphics": "グラフィックス",
      "panel.graphicsAuto": "自動",
      "panel.graphicsHardware": "ハードウェア",
      "panel.graphicsSafe": "セーフ",
      "panel.graphicsAutoSafe": "自動（現在セーフ）",
      "panel.graphicsHint": "セーフグラフィックスは、ぼかし、ガラス、フィルターの効果をオフにしてソフトウェアで描画します。グラフィックドライバーがアプリをクラッシュさせる端末向けです。「自動」は 15 分以内に 2 回クラッシュすると有効にし、そのまま維持します。「ハードウェア」は切り替えません。タップして変更します。"
    }
  },
  "ko": {
    "strings": {
      "panel.graphics": "그래픽",
      "panel.graphicsAuto": "자동",
      "panel.graphicsHardware": "하드웨어",
      "panel.graphicsSafe": "안전",
      "panel.graphicsAutoSafe": "자동(현재 안전)",
      "panel.graphicsHint": "안전 그래픽은 흐림, 유리, 필터 효과를 끄고 소프트웨어로 그립니다. 그래픽 드라이버 때문에 앱이 충돌하는 휴대폰을 위한 기능입니다. 자동은 15분 안에 두 번 충돌하면 이를 켜고 계속 유지합니다. 하드웨어는 전환하지 않습니다. 눌러서 변경하세요."
    }
  },
  "id": {
    "strings": {
      "panel.graphics": "Grafis",
      "panel.graphicsAuto": "Otomatis",
      "panel.graphicsHardware": "Perangkat keras",
      "panel.graphicsSafe": "Aman",
      "panel.graphicsAutoSafe": "Otomatis (sedang aman)",
      "panel.graphicsHint": "Grafis aman mematikan efek buram, kaca, dan filter serta menggambar dengan perangkat lunak, untuk ponsel yang driver grafisnya membuat aplikasi mogok. Otomatis mengaktifkannya setelah dua kali mogok dalam 15 menit dan membiarkannya aktif. Perangkat keras tidak pernah beralih. Ketuk untuk mengubah."
    }
  },
  "th": {
    "strings": {
      "panel.graphics": "กราฟิก",
      "panel.graphicsAuto": "อัตโนมัติ",
      "panel.graphicsHardware": "ฮาร์ดแวร์",
      "panel.graphicsSafe": "ปลอดภัย",
      "panel.graphicsAutoSafe": "อัตโนมัติ (ตอนนี้ปลอดภัย)",
      "panel.graphicsHint": "กราฟิกแบบปลอดภัยจะปิดเอฟเฟกต์เบลอ กระจก และฟิลเตอร์ แล้ววาดด้วยซอฟต์แวร์ สำหรับโทรศัพท์ที่ไดรเวอร์กราฟิกทำให้แอปขัดข้อง โหมดอัตโนมัติจะเปิดให้หลังขัดข้องสองครั้งภายใน 15 นาทีและคงไว้ ส่วนฮาร์ดแวร์จะไม่สลับเลย แตะเพื่อเปลี่ยน"
    }
  },
  "uk": {
    "strings": {
      "panel.graphics": "Графіка",
      "panel.graphicsAuto": "Автоматично",
      "panel.graphicsHardware": "Апаратна",
      "panel.graphicsSafe": "Безпечна",
      "panel.graphicsAutoSafe": "Автоматично (зараз безпечна)",
      "panel.graphicsHint": "Безпечна графіка вимикає розмиття, ефекти скла й фільтри та малює програмно, для телефонів, у яких графічний драйвер спричиняє збої застосунку. Автоматично вмикає її після двох збоїв за 15 хвилин і залишає ввімкненою. Апаратна ніколи не перемикається. Торкніться, щоб змінити."
    }
  },
  "hi": {
    "strings": {
      "panel.graphics": "ग्राफ़िक्स",
      "panel.graphicsAuto": "स्वचालित",
      "panel.graphicsHardware": "हार्डवेयर",
      "panel.graphicsSafe": "सुरक्षित",
      "panel.graphicsAutoSafe": "स्वचालित (अभी सुरक्षित)",
      "panel.graphicsHint": "सुरक्षित ग्राफ़िक्स धुंधलापन, कांच और फ़िल्टर के प्रभाव बंद कर देता है और सॉफ़्टवेयर से ड्रॉ करता है, उन फ़ोन के लिए जिनका ग्राफ़िक्स ड्राइवर ऐप को क्रैश कर देता है। स्वचालित मोड 15 मिनट में दो क्रैश के बाद इसे चालू करता है और चालू रखता है। हार्डवेयर कभी नहीं बदलता। बदलने के लिए टैप करें।"
    }
  },
  "cs": {
    "strings": {
      "panel.graphics": "Grafika",
      "panel.graphicsAuto": "Automaticky",
      "panel.graphicsHardware": "Hardware",
      "panel.graphicsSafe": "Bezpečná",
      "panel.graphicsAutoSafe": "Automaticky (nyní bezpečná)",
      "panel.graphicsHint": "Bezpečná grafika vypne rozostření, efekt skla a filtry a vykresluje softwarově, pro telefony, jejichž grafický ovladač způsobuje pád aplikace. Automaticky ji zapne po dvou pádech během 15 minut a nechá zapnutou. Hardware nikdy nepřepíná. Klepnutím změníte."
    }
  },
  "ar": {
    "strings": {
      "panel.graphics": "الرسومات",
      "panel.graphicsAuto": "تلقائي",
      "panel.graphicsHardware": "العتاد",
      "panel.graphicsSafe": "آمن",
      "panel.graphicsAutoSafe": "تلقائي (آمن الآن)",
      "panel.graphicsHint": "تعطّل الرسومات الآمنة التمويه والتأثيرات الزجاجية والمرشحات وترسم بالبرمجيات، للهواتف التي يتسبب مشغّل الرسومات فيها في تعطّل التطبيق. يشغّلها الوضع التلقائي بعد تعطّلين خلال 15 دقيقة ويُبقيها. أما العتاد فلا يبدّل أبدًا. اضغط للتغيير."
    }
  },
  "fa": {
    "strings": {
      "panel.graphics": "گرافیک",
      "panel.graphicsAuto": "خودکار",
      "panel.graphicsHardware": "سخت‌افزاری",
      "panel.graphicsSafe": "ایمن",
      "panel.graphicsAutoSafe": "خودکار (اکنون ایمن)",
      "panel.graphicsHint": "گرافیک ایمن جلوه‌های محو، شیشه و فیلتر را خاموش می‌کند و با نرم‌افزار ترسیم می‌کند؛ برای گوشی‌هایی که درایور گرافیکشان برنامه را از کار می‌اندازد. حالت خودکار آن را پس از دو خرابی در ۱۵ دقیقه روشن می‌کند و روشن نگه می‌دارد. سخت‌افزاری هرگز تغییر نمی‌کند. برای تغییر ضربه بزنید."
    }
  },
  "zh-Hant": {
    "strings": {
      "panel.graphics": "圖形",
      "panel.graphicsAuto": "自動",
      "panel.graphicsHardware": "硬體",
      "panel.graphicsSafe": "安全",
      "panel.graphicsAutoSafe": "自動（目前為安全）",
      "panel.graphicsHint": "安全圖形會關閉模糊、玻璃與濾鏡效果，並改用軟體繪製，適用於圖形驅動程式會導致應用程式當機的手機。「自動」會在 15 分鐘內當機兩次後開啟它並持續保持。「硬體」永不切換。點一下即可變更。"
    }
  }
}));
