'use strict';
// PhoneBox interface translations for the other accounts of the plans that are read with an API key (Z.ai, Ollama,
// MiniMax): the Settings row that adds them and the hint that says what they are.
// Loads after locale-zz-night.js and uses its deep merge. See docs/DEVELOPMENT.md for the locale checks.
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {},   {
    "en": {
      "strings": {
        "s.quotas.accountsTitle": "Other accounts",
        "s.quotas.accountsHint": "Z.ai, Ollama and MiniMax can have more than one account. Each one gets a card of its own on the AI quotas widget, next to the card of the provider's own key. The keys are write-only: this page never shows them again, and PhoneBox asks a provider only while an enabled page shows its quotas.",
        "s.quotas.addAccount": "＋ Add an account"
      }
    },
    "tr": {
      "strings": {
        "s.quotas.accountsTitle": "Diğer hesaplar",
        "s.quotas.accountsHint": "Z.ai, Ollama ve MiniMax'in birden fazla hesabı olabilir. Her hesap, yapay zekâ kotaları bileşeninde sağlayıcının kendi anahtarının kartının yanında kendi kartını alır. Anahtarlar yalnızca yazılabilir: bu sayfa onları bir daha göstermez ve PhoneBox bir sağlayıcıya yalnızca etkin bir sayfa kotalarını gösterdiği sürece sorar.",
        "s.quotas.addAccount": "＋ Hesap ekle"
      }
    },
    "de": {
      "strings": {
        "s.quotas.accountsTitle": "Weitere Konten",
        "s.quotas.accountsHint": "Z.ai, Ollama und MiniMax können mehrere Konten haben. Jedes bekommt eine eigene Karte im Widget „KI-Kontingente“, neben der Karte des Anbieterschlüssels selbst. Die Schlüssel sind nur zum Schreiben bestimmt: Diese Seite zeigt sie nie wieder an, und PhoneBox fragt einen Anbieter nur ab, solange eine aktive Seite dessen Kontingente zeigt.",
        "s.quotas.addAccount": "＋ Ein Konto hinzufügen"
      }
    },
    "fr": {
      "strings": {
        "s.quotas.accountsTitle": "Autres comptes",
        "s.quotas.accountsHint": "Z.ai, Ollama et MiniMax peuvent avoir plusieurs comptes. Chacun a sa propre carte dans le widget « Quotas IA », à côté de celle de la clé du fournisseur. Les clés sont en écriture seule : cette page ne les montre plus jamais, et PhoneBox n’interroge un fournisseur que tant qu’une page active affiche ses quotas.",
        "s.quotas.addAccount": "＋ Ajouter un compte"
      }
    },
    "es": {
      "strings": {
        "s.quotas.accountsTitle": "Otras cuentas",
        "s.quotas.accountsHint": "Z.ai, Ollama y MiniMax pueden tener más de una cuenta. Cada una recibe su propia tarjeta en el widget «Cuotas de IA», junto a la de la clave del propio proveedor. Las claves solo se escriben: esta página no vuelve a mostrarlas y PhoneBox solo consulta a un proveedor mientras una página activa muestre sus cuotas.",
        "s.quotas.addAccount": "＋ Añadir una cuenta"
      }
    },
    "it": {
      "strings": {
        "s.quotas.accountsTitle": "Altri account",
        "s.quotas.accountsHint": "Z.ai, Ollama e MiniMax possono avere più di un account. Ognuno riceve la sua scheda nel widget «Quote IA», accanto a quella della chiave del provider. Le chiavi si scrivono e non si rileggono: questa pagina non le mostra mai più e PhoneBox interroga un provider solo mentre una pagina attiva ne mostra le quote.",
        "s.quotas.addAccount": "＋ Aggiungi un account"
      }
    },
    "pt": {
      "strings": {
        "s.quotas.accountsTitle": "Outras contas",
        "s.quotas.accountsHint": "O Z.ai, o Ollama e o MiniMax podem ter mais de uma conta. Cada uma recebe o seu próprio cartão no widget «Quotas de IA», ao lado do cartão da chave do próprio fornecedor. As chaves são apenas de escrita: esta página nunca mais as mostra e o PhoneBox só pergunta a um fornecedor enquanto uma página ativa mostrar as suas quotas.",
        "s.quotas.addAccount": "＋ Adicionar uma conta"
      }
    },
    "pt-BR": {
      "strings": {
        "s.quotas.accountsTitle": "Outras contas",
        "s.quotas.accountsHint": "O Z.ai, o Ollama e o MiniMax podem ter mais de uma conta. Cada uma recebe o seu próprio cartão no widget «Cotas de IA», ao lado do cartão da chave do próprio provedor. As chaves são somente de gravação: esta página nunca mais as mostra e o PhoneBox só consulta um provedor enquanto uma página ativa exibir suas cotas.",
        "s.quotas.addAccount": "＋ Adicionar uma conta"
      }
    },
    "ro": {
      "strings": {
        "s.quotas.accountsTitle": "Alte conturi",
        "s.quotas.accountsHint": "Z.ai, Ollama și MiniMax pot avea mai multe conturi. Fiecare primește cartea lui proprie în widgetul «Cote AI», lângă cartea cheii furnizorului. Cheile sunt doar de scris: această pagină nu le mai arată niciodată, iar PhoneBox întreabă un furnizor doar cât timp o pagină activă arată cotele lui.",
        "s.quotas.addAccount": "＋ Adaugă un cont"
      }
    },
    "nl": {
      "strings": {
        "s.quotas.accountsTitle": "Andere accounts",
        "s.quotas.accountsHint": "Z.ai, Ollama en MiniMax kunnen elk meer dan één account hebben. Elk account krijgt een eigen kaart in de widget 'AI-quota', naast de kaart van de sleutel van de aanbieder zelf. De sleutels zijn alleen te schrijven: deze pagina toont ze nooit meer, en PhoneBox vraagt een aanbieder alleen op zolang een actieve pagina zijn quota toont.",
        "s.quotas.addAccount": "＋ Een account toevoegen"
      }
    },
    "pl": {
      "strings": {
        "s.quotas.accountsTitle": "Inne konta",
        "s.quotas.accountsHint": "Z.ai, Ollama i MiniMax mogą mieć więcej niż jedno konto. Każde dostaje własną kartę w widżecie „Kontyngenty AI”, obok karty klucza samego dostawcy. Klucze są tylko do zapisu: ta strona nigdy więcej ich nie pokazuje, a PhoneBox pyta dostawcę tylko wtedy, gdy aktywna strona pokazuje jego kontyngenty.",
        "s.quotas.addAccount": "＋ Dodaj konto"
      }
    },
    "ru": {
      "strings": {
        "s.quotas.accountsTitle": "Другие аккаунты",
        "s.quotas.accountsHint": "У Z.ai, Ollama и MiniMax может быть несколько аккаунтов. Каждый получает свою карточку на виджете «Квоты ИИ» — рядом с карточкой ключа самого провайдера. Ключи только для записи: эта страница больше их не показывает, а PhoneBox спрашивает провайдера, только пока включённая страница показывает его квоты.",
        "s.quotas.addAccount": "＋ Добавить аккаунт"
      }
    },
    "el": {
      "strings": {
        "s.quotas.accountsTitle": "Άλλοι λογαριασμοί",
        "s.quotas.accountsHint": "Το Z.ai, το Ollama και το MiniMax μπορούν να έχουν περισσότερους από έναν λογαριασμούς. Ο καθένας παίρνει δική του κάρτα στο widget «Ποσοστά AI», δίπλα στην κάρτα του κλειδιού του ίδιου του παρόχου. Τα κλειδιά γράφονται μόνο: αυτή η σελίδα δεν τα δείχνει ξανά και το PhoneBox ρωτά έναν πάροχο μόνο όσο μια ενεργή σελίδα δείχνει τα ποσοστά του.",
        "s.quotas.addAccount": "＋ Προσθήκη λογαριασμού"
      }
    },
    "vi": {
      "strings": {
        "s.quotas.accountsTitle": "Tài khoản khác",
        "s.quotas.accountsHint": "Z.ai, Ollama và MiniMax có thể có nhiều tài khoản. Mỗi tài khoản có thẻ riêng trong widget «Hạn mức AI», cạnh thẻ của khóa của chính nhà cung cấp. Khóa chỉ dùng để ghi: trang này không hiển thị lại chúng, và PhoneBox chỉ hỏi nhà cung cấp khi một trang đang bật hiển thị hạn mức của nhà cung cấp đó.",
        "s.quotas.addAccount": "＋ Thêm tài khoản"
      }
    },
    "zh": {
      "strings": {
        "s.quotas.accountsTitle": "其他账户",
        "s.quotas.accountsHint": "Z.ai、Ollama 和 MiniMax 可以有多个账户。每个账户在“AI 配额”小组件上都有自己的卡片，紧挨着该提供商自己那张密钥卡片。密钥只写不读：这个页面不会再显示它们，PhoneBox 也只在一页已启用的页面显示该提供商的配额时才会询问它。",
        "s.quotas.addAccount": "＋ 添加账户"
      }
    },
    "ja": {
      "strings": {
        "s.quotas.accountsTitle": "その他のアカウント",
        "s.quotas.accountsHint": "Z.ai、Ollama、MiniMax はアカウントを複数持てます。アカウントごとに「AI クォータ」ウィジェットに自分のカードがあり、プロバイダー自身のキーのカードの隣に並びます。キーは書き込み専用です。このページでは二度と表示されません。PhoneBox は、有効なページがプロバイダーのクォータを表示している間だけプロバイダーに問い合わせます。",
        "s.quotas.addAccount": "＋ アカウントを追加"
      }
    },
    "ko": {
      "strings": {
        "s.quotas.accountsTitle": "다른 계정",
        "s.quotas.accountsHint": "Z.ai, Ollama, MiniMax는 계정을 여러 개 가질 수 있습니다. 계정마다 「AI 할당량」 위젯에 자체 카드가 있으며, 제공업체 자체 키 카드의 옆에 놓입니다. 키는 쓰기 전용입니다. 이 페이지는 다시 보여주지 않으며, PhoneBox는 사용 중인 페이지가 해당 제공업체의 할당량을 보여줄 때만 그 제공업체에 묻습니다.",
        "s.quotas.addAccount": "＋ 계정 추가"
      }
    },
    "id": {
      "strings": {
        "s.quotas.accountsTitle": "Akun lain",
        "s.quotas.accountsHint": "Z.ai, Ollama, dan MiniMax bisa punya lebih dari satu akun. Masing-masing mendapat kartunya sendiri di widget “Kuota AI”, di sebelah kartu kunci penyedia itu sendiri. Kunci hanya untuk ditulis: halaman ini tidak pernah menampilkannya lagi, dan PhoneBox hanya menanyakan penyedia selama halaman aktif menampilkan kuotanya.",
        "s.quotas.addAccount": "＋ Tambah akun"
      }
    },
    "th": {
      "strings": {
        "s.quotas.accountsTitle": "บัญชีอื่น",
        "s.quotas.accountsHint": "Z.ai, Ollama และ MiniMax อาจมีบัญชีได้มากกว่าหนึ่งบัญชี แต่ละบัญชีจะได้การ์ดของตัวเองในวิดเจ็ต “โควตา AI” อยู่ถัดจากการ์ดคีย์ของผู้ให้บริการเอง คีย์เป็นแบบเขียนได้อย่างเดียว หน้านี้จะไม่แสดงคีย์อีก และ PhoneBox จะถามผู้ให้บริการเฉพาะเมื่อมีหน้าที่เปิดใช้งานแสดงโควตาของผู้ให้บริการนั้น",
        "s.quotas.addAccount": "＋ เพิ่มบัญชี"
      }
    },
    "uk": {
      "strings": {
        "s.quotas.accountsTitle": "Інші облікові записи",
        "s.quotas.accountsHint": "У Z.ai, Ollama і MiniMax може бути кілька облікових записів. Кожен отримує власну картку на віджеті «Квоти ШІ» — поруч із карткою ключа самого провайдера. Ключі лише для запису: ця сторінка більше їх не показує, а PhoneBox запитує провайдера, лише поки увімкнена сторінка показує його квоти.",
        "s.quotas.addAccount": "＋ Додати обліковий запис"
      }
    },
    "hi": {
      "strings": {
        "s.quotas.accountsTitle": "अन्य खाते",
        "s.quotas.accountsHint": "Z.ai, Ollama और MiniMax के एक से अधिक खाते हो सकते हैं। हर खाते को “AI कोटा” विजेट में अपना अलग कार्ड मिलता है, प्रदाता की अपनी कुंजी वाले कार्ड के बगल में। कुंजियाँ केवल लिखने के लिए हैं: यह पृष्ठ उन्हें दोबारा नहीं दिखाता, और PhoneBox किसी प्रदाता से तभी पूछता है जब कोई सक्षम पृष्ठ उसके कोटे दिखा रहा हो।",
        "s.quotas.addAccount": "＋ खाता जोड़ें"
      }
    },
    "cs": {
      "strings": {
        "s.quotas.accountsTitle": "Další účty",
        "s.quotas.accountsHint": "Z.ai, Ollama i MiniMax mohou mít více účtů. Každý účet dostane vlastní kartu ve widgetu „Kvóty AI“, vedle karty klíče samotného poskytovatele. Klíče se jen zapisují: tato stránka je už nikdy nezobrazí a PhoneBox se poskytovatele ptá jen tehdy, když jeho kvóty ukazuje zapnutá stránka.",
        "s.quotas.addAccount": "＋ Přidat účet"
      }
    },
    "ar": {
      "strings": {
        "s.quotas.accountsTitle": "حسابات أخرى",
        "s.quotas.accountsHint": "يمكن لـ Z.ai وOllama وMiniMax أن يكون لها أكثر من حساب. يحصل كل حساب على بطاقته الخاصة في أداة «حصص الذكاء الاصطناعي»، إلى جانب بطاقة مفتاح المزوّد نفسه. المفاتيح للكتابة فقط: لا تعرض هذه الصفحة المفاتيح مرة أخرى، ولا يسأل PhoneBox المزوّد إلا عندما تعرض صفحة مفعّلة حصصه.",
        "s.quotas.addAccount": "＋ إضافة حساب"
      }
    },
    "zh-Hant": {
      "strings": {
        "s.quotas.accountsTitle": "其他帳號",
        "s.quotas.accountsHint": "Z.ai、Ollama 與 MiniMax 可以有多個帳號。每個帳號在「AI 配額」小工具上都有自己的卡片，緊接著該供應商自己金鑰卡片的旁邊。金鑰只能寫入：這個頁面不會再顯示它們，PhoneBox 也只會在一個已啟用的頁面顯示該供應商的配額時才詢問它。",
        "s.quotas.addAccount": "＋ 新增帳號"
      }
    },
    "fa": {
      "strings": {
        "s.quotas.accountsTitle": "حساب‌های دیگر",
        "s.quotas.accountsHint": "Z.ai، Ollama و MiniMax می‌توانند بیش از یک حساب داشته باشند. هر حساب در ویجت «سهمیه‌های هوش مصنوعی» کارت خودش را می‌گیرد، کنار کارت کلید خودِ ارائه‌دهنده. کلیدها فقط نوشتنی‌اند: این صفحه دیگر آن‌ها را نشان نمی‌دهد و PhoneBox تنها زمانی از ارائه‌دهنده می‌پرسد که صفحه‌ای فعال سهمیه‌های او را نشان دهد.",
        "s.quotas.addAccount": "＋ افزودن حساب"
      }
    }
  }));
