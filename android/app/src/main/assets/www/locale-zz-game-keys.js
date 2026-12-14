// PhoneBox interface translations for the App console's game mode switch (Settings › General › App console). See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.console.gameMode": "Game mode: send hardware scan codes",
      "s.console.gameModeHint": "Turn this on when a game ignores the keys: some games read the keyboard by scan code and miss ordinary key events. Every key is held for a moment either way. A game running as administrator blocks input from a normal program (Windows UIPI), so PhoneBox has to run as administrator too."
    }
  },
  "tr": {
    "strings": {
      "s.console.gameMode": "Oyun modu: donanım tarama kodlarını gönder",
      "s.console.gameModeHint": "Bir oyun tuşları yok sayıyorsa bunu açın: bazı oyunlar klavyeyi tarama koduyla okur ve sıradan tuş olaylarını kaçırır. Her iki durumda da tuşlar kısa süre basılı tutulur. Yönetici olarak çalışan bir oyun, normal bir programdan gelen girişi engeller (Windows UIPI); bu yüzden PhoneBox'ın da yönetici olarak çalışması gerekir."
    }
  },
  "de": {
    "strings": {
      "s.console.gameMode": "Spielmodus: Hardware-Scancodes senden",
      "s.console.gameModeHint": "Aktivieren Sie das, wenn ein Spiel die Tasten ignoriert: Manche Spiele lesen die Tastatur per Scancode und verpassen gewöhnliche Tastenereignisse. Jede Taste wird in beiden Fällen kurz gehalten. Ein Spiel, das als Administrator läuft, blockiert Eingaben eines normalen Programms (Windows UIPI); dann muss PhoneBox ebenfalls als Administrator laufen."
    }
  },
  "fr": {
    "strings": {
      "s.console.gameMode": "Mode jeu : envoyer des codes de balayage matériels",
      "s.console.gameModeHint": "Activez-le quand un jeu ignore les touches : certains jeux lisent le clavier par code de balayage et manquent les événements de touche ordinaires. Dans les deux cas, chaque touche est maintenue un court instant. Un jeu lancé en administrateur bloque les saisies d'un programme normal (UIPI de Windows) : PhoneBox doit alors aussi s'exécuter en administrateur."
    }
  },
  "es": {
    "strings": {
      "s.console.gameMode": "Modo juego: enviar códigos de escaneo de hardware",
      "s.console.gameModeHint": "Actívalo cuando un juego ignore las teclas: algunos juegos leen el teclado por código de escaneo y no detectan los eventos de tecla normales. En ambos casos cada tecla se mantiene pulsada un instante. Un juego que se ejecuta como administrador bloquea la entrada de un programa normal (UIPI de Windows), así que PhoneBox también debe ejecutarse como administrador."
    }
  },
  "it": {
    "strings": {
      "s.console.gameMode": "Modalità gioco: invia codici di scansione hardware",
      "s.console.gameModeHint": "Attivala quando un gioco ignora i tasti: alcuni giochi leggono la tastiera tramite codice di scansione e non vedono i normali eventi di tasto. In entrambi i casi ogni tasto resta premuto per un attimo. Un gioco eseguito come amministratore blocca l'input di un programma normale (UIPI di Windows), quindi anche PhoneBox deve essere eseguito come amministratore."
    }
  },
  "pt": {
    "strings": {
      "s.console.gameMode": "Modo de jogo: enviar códigos de varredura de hardware",
      "s.console.gameModeHint": "Ative quando um jogo ignorar as teclas: alguns jogos leem o teclado por código de varredura e não detetam os eventos de tecla normais. Em ambos os casos, cada tecla é mantida premida por um instante. Um jogo executado como administrador bloqueia a entrada de um programa normal (UIPI do Windows), por isso o PhoneBox também tem de ser executado como administrador."
    }
  },
  "pt-BR": {
    "strings": {
      "s.console.gameMode": "Modo de jogo: enviar códigos de varredura de hardware",
      "s.console.gameModeHint": "Ative quando um jogo ignorar as teclas: alguns jogos leem o teclado por código de varredura e não percebem os eventos de tecla comuns. Nos dois casos, cada tecla fica pressionada por um instante. Um jogo executado como administrador bloqueia a entrada de um programa normal (UIPI do Windows), então o PhoneBox também precisa ser executado como administrador."
    }
  },
  "ro": {
    "strings": {
      "s.console.gameMode": "Mod joc: trimite coduri de scanare hardware",
      "s.console.gameModeHint": "Activează-l când un joc ignoră tastele: unele jocuri citesc tastatura după codul de scanare și nu observă evenimentele obișnuite de tastă. În ambele cazuri fiecare tastă este ținută apăsată o clipă. Un joc rulat ca administrator blochează intrarea de la un program obișnuit (UIPI din Windows), deci și PhoneBox trebuie să ruleze ca administrator."
    }
  },
  "nl": {
    "strings": {
      "s.console.gameMode": "Gamemodus: hardware-scancodes verzenden",
      "s.console.gameModeHint": "Zet dit aan als een spel de toetsen negeert: sommige spellen lezen het toetsenbord via scancodes en missen gewone toetsgebeurtenissen. In beide gevallen wordt elke toets even ingehouden. Een spel dat als beheerder draait, blokkeert invoer van een gewoon programma (Windows UIPI), dus PhoneBox moet dan ook als beheerder draaien."
    }
  },
  "pl": {
    "strings": {
      "s.console.gameMode": "Tryb gry: wysyłaj sprzętowe kody skanowania",
      "s.console.gameModeHint": "Włącz, gdy gra ignoruje klawisze: niektóre gry odczytują klawiaturę przez kody skanowania i nie widzą zwykłych zdarzeń klawiszy. W obu trybach każdy klawisz jest przez chwilę przytrzymany. Gra uruchomiona jako administrator blokuje dane wejściowe zwykłego programu (UIPI w systemie Windows), więc PhoneBox też musi działać jako administrator."
    }
  },
  "ru": {
    "strings": {
      "s.console.gameMode": "Игровой режим: отправлять аппаратные скан-коды",
      "s.console.gameModeHint": "Включите, если игра игнорирует клавиши: некоторые игры читают клавиатуру по скан-кодам и не замечают обычные события клавиш. В обоих режимах каждая клавиша удерживается короткое время. Игра, запущенная от имени администратора, блокирует ввод от обычной программы (UIPI в Windows), поэтому PhoneBox тоже нужно запускать от имени администратора."
    }
  },
  "el": {
    "strings": {
      "s.console.gameMode": "Λειτουργία παιχνιδιού: αποστολή κωδικών σάρωσης υλικού",
      "s.console.gameModeHint": "Ενεργοποιήστε το όταν ένα παιχνίδι αγνοεί τα πλήκτρα: ορισμένα παιχνίδια διαβάζουν το πληκτρολόγιο μέσω κωδικών σάρωσης και χάνουν τα συνηθισμένα συμβάντα πλήκτρων. Και στις δύο περιπτώσεις κάθε πλήκτρο κρατιέται πατημένο για λίγο. Ένα παιχνίδι που εκτελείται ως διαχειριστής μπλοκάρει την είσοδο από ένα κανονικό πρόγραμμα (UIPI των Windows), οπότε και το PhoneBox πρέπει να εκτελείται ως διαχειριστής."
    }
  },
  "vi": {
    "strings": {
      "s.console.gameMode": "Chế độ chơi game: gửi mã quét phần cứng",
      "s.console.gameModeHint": "Bật khi một trò chơi bỏ qua các phím: một số trò chơi đọc bàn phím bằng mã quét và bỏ lỡ các sự kiện phím thông thường. Trong cả hai trường hợp, mỗi phím đều được giữ trong giây lát. Trò chơi chạy với quyền quản trị viên sẽ chặn đầu vào từ một chương trình thông thường (UIPI của Windows), nên PhoneBox cũng phải chạy với quyền quản trị viên."
    }
  },
  "zh": {
    "strings": {
      "s.console.gameMode": "游戏模式：发送硬件扫描码",
      "s.console.gameModeHint": "当游戏不响应按键时请开启：有些游戏通过扫描码读取键盘，会漏掉普通的按键事件。无论是否开启，每个按键都会短暂按住。以管理员身份运行的游戏会阻止普通程序的输入（Windows UIPI），此时 PhoneBox 也必须以管理员身份运行。"
    }
  },
  "ja": {
    "strings": {
      "s.console.gameMode": "ゲームモード：ハードウェアのスキャンコードを送信",
      "s.console.gameModeHint": "ゲームがキーを無視するときにオンにしてください。ゲームによってはキーボードをスキャンコードで読み取り、通常のキーイベントを取りこぼします。どちらの場合も、各キーは一瞬押し続けられます。管理者として実行中のゲームは、通常のプログラムからの入力を遮断します（Windows の UIPI）。その場合は PhoneBox も管理者として実行する必要があります。"
    }
  },
  "ko": {
    "strings": {
      "s.console.gameMode": "게임 모드: 하드웨어 스캔 코드 보내기",
      "s.console.gameModeHint": "게임이 키를 무시할 때 켜세요. 일부 게임은 스캔 코드로 키보드를 읽어 일반 키 이벤트를 놓칩니다. 어느 쪽이든 각 키는 잠시 눌린 채로 유지됩니다. 관리자 권한으로 실행 중인 게임은 일반 프로그램의 입력을 차단하므로(Windows UIPI) PhoneBox도 관리자 권한으로 실행해야 합니다."
    }
  },
  "id": {
    "strings": {
      "s.console.gameMode": "Mode game: kirim kode pindai perangkat keras",
      "s.console.gameModeHint": "Aktifkan saat game mengabaikan tombol: sebagian game membaca keyboard lewat kode pindai dan melewatkan peristiwa tombol biasa. Dalam kedua kasus, setiap tombol ditahan sesaat. Game yang berjalan sebagai administrator memblokir input dari program biasa (UIPI Windows), sehingga PhoneBox juga harus berjalan sebagai administrator."
    }
  },
  "th": {
    "strings": {
      "s.console.gameMode": "โหมดเกม: ส่งรหัสสแกนฮาร์ดแวร์",
      "s.console.gameModeHint": "เปิดใช้เมื่อเกมไม่ตอบสนองต่อปุ่ม: บางเกมอ่านคีย์บอร์ดด้วยรหัสสแกนและพลาดเหตุการณ์ปุ่มทั่วไป ไม่ว่าจะเปิดหรือไม่ แต่ละปุ่มจะถูกกดค้างไว้ชั่วครู่ เกมที่ทำงานในฐานะผู้ดูแลระบบจะบล็อกอินพุตจากโปรแกรมทั่วไป (UIPI ของ Windows) ดังนั้น PhoneBox ต้องทำงานในฐานะผู้ดูแลระบบด้วย"
    }
  },
  "uk": {
    "strings": {
      "s.console.gameMode": "Ігровий режим: надсилати апаратні скан-коди",
      "s.console.gameModeHint": "Увімкніть, якщо гра ігнорує клавіші: деякі ігри читають клавіатуру за скан-кодами й пропускають звичайні події клавіш. В обох режимах кожна клавіша утримується короткий час. Гра, запущена від імені адміністратора, блокує введення від звичайної програми (UIPI у Windows), тож PhoneBox теж має працювати від імені адміністратора."
    }
  },
  "hi": {
    "strings": {
      "s.console.gameMode": "गेम मोड: हार्डवेयर स्कैन कोड भेजें",
      "s.console.gameModeHint": "जब कोई गेम कुंजियों को अनदेखा करे तो इसे चालू करें: कुछ गेम कीबोर्ड को स्कैन कोड से पढ़ते हैं और सामान्य कुंजी इवेंट चूक जाते हैं। दोनों स्थितियों में हर कुंजी थोड़ी देर दबी रहती है। एडमिनिस्ट्रेटर के रूप में चल रहा गेम सामान्य प्रोग्राम से आने वाले इनपुट को रोकता है (Windows UIPI), इसलिए PhoneBox को भी एडमिनिस्ट्रेटर के रूप में चलाना होगा।"
    }
  },
  "cs": {
    "strings": {
      "s.console.gameMode": "Herní režim: odesílat hardwarové skenkódy",
      "s.console.gameModeHint": "Zapněte, když hra klávesy ignoruje: některé hry čtou klávesnici přes skenkódy a obyčejné klávesové události jim unikají. V obou případech se každá klávesa na okamžik podrží. Hra spuštěná jako správce blokuje vstup od běžného programu (UIPI ve Windows), takže PhoneBox musí běžet jako správce také."
    }
  },
  "ar": {
    "strings": {
      "s.console.gameMode": "وضع الألعاب: إرسال أكواد المسح (Scan Codes) الخاصة بالعتاد",
      "s.console.gameModeHint": "فعّله عندما تتجاهل لعبة ما المفاتيح: بعض الألعاب تقرأ لوحة المفاتيح عبر أكواد المسح وتفوّتها أحداث المفاتيح العادية. في الحالتين يُبقى كل مفتاح مضغوطًا للحظة. اللعبة التي تعمل كمسؤول تحجب الإدخال من برنامج عادي (UIPI في Windows)، لذا يجب أن يعمل PhoneBox كمسؤول أيضًا."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.console.gameMode": "遊戲模式：傳送硬體掃描碼",
      "s.console.gameModeHint": "當遊戲不理會按鍵時請開啟：有些遊戲透過掃描碼讀取鍵盤，會漏掉一般的按鍵事件。無論是否開啟，每個按鍵都會短暫按住。以系統管理員身分執行的遊戲會封鎖一般程式的輸入（Windows UIPI），此時 PhoneBox 也必須以系統管理員身分執行。"
    }
  },
  "fa": {
    "strings": {
      "s.console.gameMode": "حالت بازی: ارسال کدهای اسکن سخت‌افزاری",
      "s.console.gameModeHint": "وقتی بازی کلیدها را نادیده می‌گیرد آن را روشن کنید: برخی بازی‌ها صفحه‌کلید را با کد اسکن می‌خوانند و رویدادهای معمولی کلید را از دست می‌دهند. در هر دو حالت هر کلید لحظه‌ای نگه داشته می‌شود. بازی‌ای که با دسترسی مدیر اجرا می‌شود ورودی برنامهٔ معمولی را مسدود می‌کند (UIPI در ویندوز)، بنابراین PhoneBox هم باید با دسترسی مدیر اجرا شود."
    }
  }
}));
