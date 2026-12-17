'use strict';
// PhoneBox interface translations for the OpenCode Go quota: the Settings key field and the hint that says what
// the key is for. Loads after locale-zz-night.js and uses its deep merge. See docs/DEVELOPMENT.md for the locale checks.
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {},   {
    "en": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API key",
        "s.quotas.opencodeGoRemoveKey": "Remove the saved key",
        "s.quotas.opencodeGoHint": "OpenCode Go (off by default) needs the API key of your plan: paste it below, or set the OPENCODE_GO_API_KEY environment variable. The key is write-only: this page never shows it again. PhoneBox asks opencode.ai only while an enabled page shows OpenCode Go quotas, and never sends the key to the phone or the log."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "tr": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API anahtarı",
        "s.quotas.opencodeGoRemoveKey": "Kayıtlı anahtarı kaldır",
        "s.quotas.opencodeGoHint": "OpenCode Go (varsayılan olarak kapalı) planınızın API anahtarını ister: aşağıya yapıştırın ya da OPENCODE_GO_API_KEY ortam değişkenini ayarlayın. Anahtar yalnızca yazılabilir: bu sayfa onu bir daha göstermez. PhoneBox yalnızca etkin bir sayfa OpenCode Go kotalarını gösterdiği sürece opencode.ai adresine sorar ve anahtarı ne telefona ne de günlüğe gönderir."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "de": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API-Schlüssel",
        "s.quotas.opencodeGoRemoveKey": "Gespeicherten Schlüssel entfernen",
        "s.quotas.opencodeGoHint": "OpenCode Go (standardmäßig aus) braucht den API-Schlüssel deines Plans: unten einfügen oder die Umgebungsvariable OPENCODE_GO_API_KEY setzen. Der Schlüssel ist nur zum Schreiben bestimmt: Diese Seite zeigt ihn nie wieder an. PhoneBox fragt opencode.ai nur ab, solange eine aktive Seite die Kontingente von OpenCode Go zeigt, und sendet den Schlüssel weder ans Telefon noch ins Protokoll."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "fr": {
      "strings": {
        "s.quotas.opencodeGoKey": "Clé API OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Supprimer la clé enregistrée",
        "s.quotas.opencodeGoHint": "OpenCode Go (désactivé par défaut) a besoin de la clé API de votre forfait : collez-la ci-dessous ou définissez la variable d'environnement OPENCODE_GO_API_KEY. La clé est en écriture seule : cette page ne la montre plus jamais. PhoneBox n'interroge opencode.ai que tant qu'une page active affiche les quotas OpenCode Go, et n'envoie la clé ni au téléphone ni dans le journal."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "es": {
      "strings": {
        "s.quotas.opencodeGoKey": "Clave API de OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Quitar la clave guardada",
        "s.quotas.opencodeGoHint": "OpenCode Go (desactivado por defecto) necesita la clave API de tu plan: pégala abajo o define la variable de entorno OPENCODE_GO_API_KEY. La clave solo se escribe: esta página no vuelve a mostrarla. PhoneBox solo consulta opencode.ai mientras una página activa muestre las cuotas de OpenCode Go, y nunca envía la clave al teléfono ni al registro."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "it": {
      "strings": {
        "s.quotas.opencodeGoKey": "Chiave API di OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Rimuovi la chiave salvata",
        "s.quotas.opencodeGoHint": "OpenCode Go (disattivato per impostazione predefinita) ha bisogno della chiave API del tuo piano: incollala qui sotto o imposta la variabile d'ambiente OPENCODE_GO_API_KEY. La chiave si scrive e non si rilegge: questa pagina non la mostra mai più. PhoneBox interroga opencode.ai solo mentre una pagina attiva mostra le quote di OpenCode Go e non manda mai la chiave al telefono o al registro."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "pt": {
      "strings": {
        "s.quotas.opencodeGoKey": "Chave de API do OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Remover a chave guardada",
        "s.quotas.opencodeGoHint": "O OpenCode Go (desligado por omissão) precisa da chave de API do seu plano: cole-a abaixo ou defina a variável de ambiente OPENCODE_GO_API_KEY. A chave só se escreve: esta página nunca mais a mostra. O PhoneBox só pergunta ao opencode.ai enquanto uma página ativa mostrar as quotas do OpenCode Go, e nunca envia a chave para o telefone ou para o registo."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "pt-BR": {
      "strings": {
        "s.quotas.opencodeGoKey": "Chave de API do OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Remover a chave salva",
        "s.quotas.opencodeGoHint": "O OpenCode Go (desligado por padrão) precisa da chave de API do seu plano: cole abaixo ou defina a variável de ambiente OPENCODE_GO_API_KEY. A chave é somente de escrita: esta página nunca mais a mostra. O PhoneBox só consulta o opencode.ai enquanto uma página ativa mostrar as cotas do OpenCode Go, e nunca envia a chave para o celular ou para o log."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "ro": {
      "strings": {
        "s.quotas.opencodeGoKey": "Cheie API OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Șterge cheia salvată",
        "s.quotas.opencodeGoHint": "OpenCode Go (dezactivat implicit) are nevoie de cheia API a planului tău: lipește-o mai jos sau setează variabila de mediu OPENCODE_GO_API_KEY. Cheia se scrie și nu se mai citește: această pagină nu o mai arată niciodată. PhoneBox întreabă opencode.ai doar cât timp o pagină activă arată cotele OpenCode Go și nu trimite niciodată cheia la telefon sau în jurnal."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "nl": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API-sleutel",
        "s.quotas.opencodeGoRemoveKey": "Opgeslagen sleutel verwijderen",
        "s.quotas.opencodeGoHint": "OpenCode Go (standaard uit) heeft de API-sleutel van je abonnement nodig: plak die hieronder of stel de omgevingsvariabele OPENCODE_GO_API_KEY in. De sleutel wordt alleen geschreven: deze pagina toont hem nooit meer. PhoneBox vraagt opencode.ai alleen zolang een actieve pagina de quota van OpenCode Go toont en stuurt de sleutel nooit naar de telefoon of het logboek."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "pl": {
      "strings": {
        "s.quotas.opencodeGoKey": "Klucz API OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Usuń zapisany klucz",
        "s.quotas.opencodeGoHint": "OpenCode Go (domyślnie wyłączony) potrzebuje klucza API Twojego planu: wklej go poniżej albo ustaw zmienną środowiskową OPENCODE_GO_API_KEY. Klucz jest tylko do zapisu: ta strona nigdy więcej go nie pokaże. PhoneBox pyta opencode.ai tylko wtedy, gdy aktywna strona pokazuje limity OpenCode Go, i nigdy nie wysyła klucza do telefonu ani do dziennika."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "ru": {
      "strings": {
        "s.quotas.opencodeGoKey": "API-ключ OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Убрать сохранённый ключ",
        "s.quotas.opencodeGoHint": "OpenCode Go (по умолчанию выключен) требует ключ API вашего плана: вставьте его ниже или задайте переменную окружения OPENCODE_GO_API_KEY. Ключ только для записи: эта страница больше его не покажет. PhoneBox спрашивает opencode.ai, только пока включённая страница показывает квоты OpenCode Go, и никогда не отправляет ключ на телефон или в журнал."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "el": {
      "strings": {
        "s.quotas.opencodeGoKey": "Κλειδί API του OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Κατάργηση του αποθηκευμένου κλειδιού",
        "s.quotas.opencodeGoHint": "Το OpenCode Go (απενεργοποιημένο από προεπιλογή) χρειάζεται το κλειδί API του πλανού σας: επικολλήστε το παρακάτω ή ορίστε τη μεταβλητή περιβάλλοντος OPENCODE_GO_API_KEY. Το κλειδί γράφεται μόνο: αυτή η σελίδα δεν το δείχνει ξανά. Το PhoneBox ρωτά το opencode.ai μόνο όσο μια ενεργή σελίδα δείχνει τα όριά του OpenCode Go, και δεν στέλνει ποτέ το κλειδί στο τηλέφωνο ή στο αρχείο καταγραφής."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "vi": {
      "strings": {
        "s.quotas.opencodeGoKey": "Khóa API của OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Xóa khóa đã lưu",
        "s.quotas.opencodeGoHint": "OpenCode Go (tắt mặc định) cần khóa API của gói của bạn: dán vào bên dưới hoặc đặt biến môi trường OPENCODE_GO_API_KEY. Khóa chỉ dùng để ghi: trang này không hiện lại nó. PhoneBox chỉ hỏi opencode.ai khi một trang đang bật hiển thị hạn mức của OpenCode Go, và không bao giờ gửi khóa đó cho điện thoại hay nhật ký."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "zh": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API 密钥",
        "s.quotas.opencodeGoRemoveKey": "删除已保存的密钥",
        "s.quotas.opencodeGoHint": "OpenCode Go（默认关闭）需要你套餐的 API 密钥：粘贴到下面，或设置 OPENCODE_GO_API_KEY 环境变量。密钥只写不读：这个页面不会再显示它。PhoneBox 只在一页已启用的页面显示 OpenCode Go 配额时才会询问 opencode.ai，而且绝不会把密钥发送到手机或日志。"
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "ja": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API キー",
        "s.quotas.opencodeGoRemoveKey": "保存されたキーを削除",
        "s.quotas.opencodeGoHint": "OpenCode Go（既定ではオフ）はプランの API キーが必要です。下に貼り付けるか、OPENCODE_GO_API_KEY 環境変数を設定してください。キーは書き込み専用です。このページでは二度と表示されません。PhoneBox は、有効なページが OpenCode Go のクォータを表示している間だけ opencode.ai に問い合わせ、キーをスマートフォンにもログにも送りません。"
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "ko": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API 키",
        "s.quotas.opencodeGoRemoveKey": "저장된 키 삭제",
        "s.quotas.opencodeGoHint": "OpenCode Go(기본값 꺼짐)는 요금제의 API 키가 필요합니다: 아래에 붙여 넣거나 OPENCODE_GO_API_KEY 환경 변수를 설정하세요. 키는 쓰기 전용입니다. 이 페이지에서는 다시 보여주지 않습니다. PhoneBox는 사용 중인 페이지가 OpenCode Go 할당량을 보여줄 때만 opencode.ai에 물으며, 키를 휴대전화나 로그로 보내지 않습니다."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "id": {
      "strings": {
        "s.quotas.opencodeGoKey": "Kunci API OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Hapus kunci yang tersimpan",
        "s.quotas.opencodeGoHint": "OpenCode Go (nonaktif secara bawaan) memerlukan kunci API paket Anda: tempel di bawah atau setel variabel lingkungan OPENCODE_GO_API_KEY. Kunci hanya untuk ditulis: halaman ini tidak akan menampilkannya lagi. PhoneBox hanya menanyakan opencode.ai selama halaman aktif menampilkan kuota OpenCode Go, dan tidak pernah mengirim kunci ke ponsel atau ke log."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "th": {
      "strings": {
        "s.quotas.opencodeGoKey": "คีย์ API ของ OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "ลบคีย์ที่บันทึกไว้",
        "s.quotas.opencodeGoHint": "OpenCode Go (ปิดไว้โดยค่าเริ่มต้น) ต้องใช้คีย์ API ของแพ็กเกจคุณ: วางไว้ด้านล่าง หรือตั้งค่าตัวแปรสภาพแวดล้อม OPENCODE_GO_API_KEY คีย์เขียนได้อย่างเดียว: หน้านี้จะไม่แสดงมันอีก PhoneBox จะถาม opencode.ai เฉพาะเมื่อหน้าที่เปิดใช้งานแสดงโควตาของ OpenCode Go และจะไม่ส่งคีย์ไปยังโทรศัพท์หรือบันทึก log เด็ดขาด"
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "uk": {
      "strings": {
        "s.quotas.opencodeGoKey": "API-ключ OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Прибрати збережений ключ",
        "s.quotas.opencodeGoHint": "OpenCode Go (типово вимкнено) потребує API-ключ вашого плану: вставте його нижче або задайте змінну середовища OPENCODE_GO_API_KEY. Ключ лише для запису: ця сторінка більше його не показує. PhoneBox питає opencode.ai, лише поки увімкнена сторінка показує квоти OpenCode Go, і ніколи не надсилає ключ на телефон або в журнал."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "hi": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API कुंजी",
        "s.quotas.opencodeGoRemoveKey": "सहेजी गई कुंजी हटाएँ",
        "s.quotas.opencodeGoHint": "OpenCode Go (डिफ़ॉल्ट रूप से बंद) को आपके प्लान की API कुंजी चाहिए: उसे नीचे चिपकाएँ या OPENCODE_GO_API_KEY वातावरण चर सेट करें। कुंजी केवल लिखने के लिए है: यह पृष्ठ उसे दोबारा नहीं दिखाता। PhoneBox तब तक opencode.ai से पूछता है जब तक कोई सक्षम पृष्ठ OpenCode Go के कोटे दिखा रहा हो, और कुंजी को न फ़ोन में भेजता है न लॉग में।"
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "cs": {
      "strings": {
        "s.quotas.opencodeGoKey": "Klíč API OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "Odebrat uložený klíč",
        "s.quotas.opencodeGoHint": "OpenCode Go (ve výchozím stavu vypnuto) potřebuje klíč API vašeho plánu: vložte ho níže nebo nastavte proměnnou prostředí OPENCODE_GO_API_KEY. Klíč se jen zapisuje: tato stránka ho už nikdy nezobrazí. PhoneBox se ptá opencode.ai jen tehdy, když aktivní stránka ukazuje kvóty OpenCode Go, a nikdy neposílá klíč do telefonu ani do protokolu."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "ar": {
      "strings": {
        "s.quotas.opencodeGoKey": "مفتاح API لـ OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "إزالة المفتاح المحفوظ",
        "s.quotas.opencodeGoHint": "يحتاج OpenCode Go (معطّل افتراضيًا) إلى مفتاح API الخاص بخطتك: الصقه أدناه أو عيّن متغيّر البيئة OPENCODE_GO_API_KEY. المفتاح للكتابة فقط: لن تعرضه هذه الصفحة مرة أخرى. لا يسأل PhoneBox opencode.ai إلا ما دامت صفحة مفعّلة تعرض حصص OpenCode Go، ولا يرسل المفتاح إطلاقًا إلى الهاتف أو إلى السجل."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "zh-Hant": {
      "strings": {
        "s.quotas.opencodeGoKey": "OpenCode Go API 金鑰",
        "s.quotas.opencodeGoRemoveKey": "移除已儲存的金鑰",
        "s.quotas.opencodeGoHint": "OpenCode Go（預設關閉）需要你方案的 API 金鑰：貼到下面，或設定 OPENCODE_GO_API_KEY 環境變數。金鑰只能寫入：這個頁面不會再顯示它。PhoneBox 只在一頁已啟用的頁面顯示 OpenCode Go 配額時才會詢問 opencode.ai，而且絕不會把金鑰傳送到手機或日誌。"
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    },
    "fa": {
      "strings": {
        "s.quotas.opencodeGoKey": "کلید API برای OpenCode Go",
        "s.quotas.opencodeGoRemoveKey": "حذف کلید ذخیره‌شده",
        "s.quotas.opencodeGoHint": "OpenCode Go (به‌طور پیش‌فرض خاموش) به کلید API طرح شما نیاز دارد: آن را پایین بچسبانید یا متغیر محیطی OPENCODE_GO_API_KEY را تنظیم کنید. کلید فقط نوشتنی است: این صفحه دیگر آن را نشان نمی‌دهد. PhoneBox تنها زمانی از opencode.ai می‌پرسد که صفحه‌ای فعال سهمیه‌های OpenCode Go را نشان دهد، و هرگز کلید را به گوشی یا گزارش نمی‌فرستد."
      },
      "catalog": {
        "OpenCode Go": "OpenCode Go"
      }
    }
  }));
