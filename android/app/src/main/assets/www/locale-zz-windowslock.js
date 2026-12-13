// PhoneBox interface translations for the settings page's "Follow the computer lock, sleep and resume" option on Windows. See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.kiosk.followWindowsLock": "Follow the computer lock, sleep and resume: turn the phone screen off when Windows locks or goes to sleep; wake it and open PhoneBox when Windows unlocks or wakes up (ADB required; only the phone chosen in Phone to use; a lock screen with a PIN, pattern or password still asks you)"
    }
  },
  "tr": {
    "strings": {
      "s.kiosk.followWindowsLock": "Bilgisayarın kilidini, uykusunu ve uyanmasını izle: Windows kilitlenince veya uykuya geçince telefon ekranını kapat; Windows kilidi açılınca veya uyanınca telefonu uyandırıp PhoneBox'ı aç (ADB gerekir; yalnızca Kullanılacak telefon olarak seçilen telefon; PIN, desen veya parolalı kilit ekranı yine de sizden ister)"
    }
  },
  "de": {
    "strings": {
      "s.kiosk.followWindowsLock": "Sperre, Ruhezustand und Fortsetzung des Computers folgen: Bildschirm des Telefons ausschalten, wenn Windows sperrt oder in den Ruhezustand geht; Telefon wecken und PhoneBox öffnen, wenn Windows entsperrt oder aufwacht (ADB erforderlich; nur das unter Verwendetes Telefon gewählte Telefon; ein Sperrbildschirm mit PIN, Muster oder Passwort fragt weiterhin nach Ihnen)"
    }
  },
  "fr": {
    "strings": {
      "s.kiosk.followWindowsLock": "Suivre le verrouillage, la mise en veille et la reprise de l'ordinateur : éteindre l'écran du téléphone quand Windows se verrouille ou se met en veille ; le réveiller et ouvrir PhoneBox quand Windows se déverrouille ou reprend (ADB requis ; uniquement le téléphone choisi dans Téléphone à utiliser ; un écran de verrouillage avec code PIN, schéma ou mot de passe demande toujours votre intervention)"
    }
  },
  "es": {
    "strings": {
      "s.kiosk.followWindowsLock": "Seguir el bloqueo, la suspensión y la reanudación del equipo: apagar la pantalla del teléfono cuando Windows se bloquee o se suspenda; despertarlo y abrir PhoneBox cuando Windows se desbloquee o se reanude (requiere ADB; solo el teléfono elegido en Teléfono a usar; una pantalla de bloqueo con PIN, patrón o contraseña sigue pidiéndolo a usted)"
    }
  },
  "it": {
    "strings": {
      "s.kiosk.followWindowsLock": "Segui blocco, sospensione e ripresa del computer: spegni lo schermo del telefono quando Windows si blocca o va in sospensione; riattivalo e apri PhoneBox quando Windows si sblocca o riprende (richiede ADB; solo il telefono scelto in Telefono da usare; una schermata di blocco con PIN, sequenza o password chiede comunque a te)"
    }
  },
  "pt": {
    "strings": {
      "s.kiosk.followWindowsLock": "Seguir o bloqueio, a suspensão e a retoma do computador: desligar o ecrã do telemóvel quando o Windows bloqueia ou suspende; acordá-lo e abrir o PhoneBox quando o Windows desbloqueia ou retoma (requer ADB; apenas o telefone escolhido em Telefone a usar; um ecrã de bloqueio com PIN, padrão ou palavra-passe continua a pedir a si)"
    }
  },
  "pt-BR": {
    "strings": {
      "s.kiosk.followWindowsLock": "Seguir o bloqueio, a suspensão e a retomada do computador: desligar a tela do celular quando o Windows bloquear ou suspender; acordá-lo e abrir o PhoneBox quando o Windows desbloquear ou retomar (requer ADB; apenas o telefone escolhido em Telefone para usar; uma tela de bloqueio com PIN, padrão ou senha continua pedindo você)"
    }
  },
  "ro": {
    "strings": {
      "s.kiosk.followWindowsLock": "Urmează blocarea, repausul și reluarea computerului: stinge ecranul telefonului când Windows se blochează sau intră în repaus; trezește-l și deschide PhoneBox când Windows se deblochează sau se reia (necesită ADB; doar telefonul ales la Telefonul folosit; un ecran de blocare cu PIN, model sau parolă tot îți cere ție)"
    }
  },
  "nl": {
    "strings": {
      "s.kiosk.followWindowsLock": "Vergrendeling, slaapstand en hervatten van de computer volgen: zet het telefoonscherm uit wanneer Windows vergrendelt of in de slaapstand gaat; wek de telefoon en open PhoneBox wanneer Windows ontgrendelt of hervat (ADB vereist; alleen de telefoon gekozen bij Te gebruiken telefoon; een vergrendelscherm met pincode, patroon of wachtwoord vraagt nog steeds om u)"
    }
  },
  "pl": {
    "strings": {
      "s.kiosk.followWindowsLock": "Podążaj za blokadą, uśpieniem i wznowieniem komputera: wyłącz ekran telefonu, gdy Windows się zablokuje lub uśnie; obudź go i otwórz PhoneBox, gdy Windows się odblokuje lub wznowi pracę (wymaga ADB; tylko telefon wybrany w Wybrany telefon; ekran blokady z PIN-em, wzorem lub hasłem nadal wymaga Ciebie)"
    }
  },
  "ru": {
    "strings": {
      "s.kiosk.followWindowsLock": "Следовать блокировке, спящему режиму и пробуждению компьютера: выключать экран телефона, когда Windows блокируется или засыпает, и будить его вместе с PhoneBox при разблокировке или пробуждении (нужен ADB; только телефон, выбранный в разделе «Какой телефон использовать»; экран блокировки с PIN-кодом, графическим ключом или паролем по-прежнему ждёт вас)"
    }
  },
  "el": {
    "strings": {
      "s.kiosk.followWindowsLock": "Παρακολούθηση κλειδώματος, αναστολής και συνέχισης του υπολογιστή: σβήνει η οθόνη του τηλεφώνου όταν το Windows κλειδώνει ή αναστέλλεται· ξυπνά και ανοίγει το PhoneBox όταν το Windows ξεκλειδώνει ή συνεχίζει (απαιτείται ADB· μόνο το τηλέφωνο που έχει επιλεγεί στο Τηλέφωνο για τον πίνακα· η οθόνη κλειδώματος με PIN, μοτίβο ή κωδικό ζητά πάντα εσάς)"
    }
  },
  "vi": {
    "strings": {
      "s.kiosk.followWindowsLock": "Theo dõi khóa, ngủ và tiếp tục của máy tính: tắt màn hình điện thoại khi Windows khóa hoặc chuyển sang chế độ ngủ; đánh thức và mở PhoneBox khi Windows mở khóa hoặc tiếp tục (cần ADB; chỉ điện thoại được chọn trong Điện thoại sẽ dùng; màn hình khóa có PIN, hình mở khóa hoặc mật khẩu vẫn do bạn mở)"
    }
  },
  "zh": {
    "strings": {
      "s.kiosk.followWindowsLock": "跟随电脑锁屏、睡眠和唤醒：Windows 锁定或进入睡眠时关闭手机屏幕；Windows 解锁或唤醒时唤醒手机并打开 PhoneBox（需要 ADB；仅限在“使用的手机”中选择的手机；带 PIN、图案或密码的锁屏仍需您自己解锁）"
    }
  },
  "ja": {
    "strings": {
      "s.kiosk.followWindowsLock": "コンピュータのロック、スリープ、復帰に従う: Windows がロックまたはスリープするときは携帯電話の画面をオフにします。Windows のロック解除または復帰時は携帯電話を起こして PhoneBox を開きます（ADB が必要です。「使用する電話」で選んだ電話のみ。PIN、パターン、パスワードのロック画面は引き続き手動で解除します）"
    }
  },
  "ko": {
    "strings": {
      "s.kiosk.followWindowsLock": "컴퓨터의 잠금, 절전, 복귀를 따릅니다. Windows가 잠기거나 절전 모드로 들어가면 휴대폰 화면을 끄고, Windows 잠금이 해제되거나 복귀하면 휴대폰을 깨워 PhoneBox를 엽니다 (ADB 필요, '사용할 전화'에서 선택한 휴대폰에만 적용, PIN·패턴·비밀번호 잠금 화면은 직접 해제해야 함)"
    }
  },
  "id": {
    "strings": {
      "s.kiosk.followWindowsLock": "Ikuti kunci, tidur, dan lanjut komputer: matikan layar ponsel saat Windows terkunci atau masuk mode tidur; bangunkan dan buka PhoneBox saat Windows dibuka kuncinya atau dilanjutkan (ADB diperlukan; hanya ponsel yang dipilih di Telepon yang akan digunakan; layar kunci dengan PIN, pola, atau sandi tetap meminta Anda)"
    }
  },
  "th": {
    "strings": {
      "s.kiosk.followWindowsLock": "ตามการล็อก การสลีป และการกลับมาทำงานของคอมพิวเตอร์: ปิดหน้าจอโทรศัพท์เมื่อ Windows ล็อกหรือเข้าสู่โหมดสลีป ปลุกโทรศัพท์และเปิด PhoneBox เมื่อ Windows ปลดล็อกหรือกลับมาทำงาน (ต้องใช้ ADB เฉพาะโทรศัพท์ที่เลือกไว้ใน โทรศัพท์ที่จะใช้ หน้าจอล็อกที่มี PIN รูปแบบ หรือรหัสผ่านยังต้องให้คุณปลดล็อกเอง)"
    }
  },
  "uk": {
    "strings": {
      "s.kiosk.followWindowsLock": "Стежити за блокуванням, сплячим режимом і відновленням комп’ютера: вимикати екран телефона, коли Windows блокується або засинає, і будити його разом із PhoneBox під час розблокування чи відновлення (потрібен ADB; лише телефон, вибраний у розділі «Телефон, яким слід скористатися»; екран блокування з PIN-кодом, ключем чи паролем і далі чекає на вас)"
    }
  },
  "hi": {
    "strings": {
      "s.kiosk.followWindowsLock": "कंप्यूटर के लॉक, स्लीप और रेज़्यूम का पालन करें: जब Windows लॉक हो या स्लीप में जाए तो फ़ोन की स्क्रीन बंद करें; जब Windows अनलॉक हो या फिर चालू हो तो फ़ोन को जगाकर PhoneBox खोलें (ADB आवश्यक; केवल \"उपयोग में फोन\" में चुना गया फ़ोन; PIN, पैटर्न या पासवर्ड वाली लॉक स्क्रीन फिर भी आपसे ही खुलवाएगी)"
    }
  },
  "cs": {
    "strings": {
      "s.kiosk.followWindowsLock": "Sledovat zámek, spánek a probuzení počítače: vypnout obrazovku telefonu, když se Windows zamkne nebo přejde do spánku; probudit jej a otevřít PhoneBox, když se Windows odemkne nebo probudí (vyžaduje ADB; jen telefon vybraný v Telefon k použití; zamykací obrazovka s PIN, gestem nebo heslem se stále ptá vás)"
    }
  },
  "ar": {
    "strings": {
      "s.kiosk.followWindowsLock": "اتباع قفل الحاسوب ونومه واستئنافه: إطفاء شاشة الهاتف عند قفل Windows أو دخوله في وضع السكون؛ وإيقاظه وفتح PhoneBox عند إلغاء القفل أو الاستئناف (يتطلب ADB؛ الهاتف المختار في «الهاتف المستخدم» فقط؛ وتبقى شاشة القفل برقم PIN أو النمط أو كلمة المرور تطلب منك فتحها بنفسك)"
    }
  },
  "zh-Hant": {
    "strings": {
      "s.kiosk.followWindowsLock": "跟隨電腦鎖定、睡眠和喚醒：Windows 鎖定或進入睡眠時關閉手機螢幕；Windows 解鎖或喚醒時喚醒手機並開啟 PhoneBox（需要 ADB；僅限在「使用的手機」中選擇的手機；有 PIN、圖形或密碼的鎖定畫面仍需由您自己解鎖）"
    }
  },
  "fa": {
    "strings": {
      "s.kiosk.followWindowsLock": "پیروی از قفل، خواب و بازگشت رایانه: وقتی Windows قفل می‌شود یا به خواب می‌رود صفحه گوشی خاموش شود؛ وقتی Windows قفلش باز می‌شود یا از خواب برمی‌گردد گوشی بیدار و PhoneBox باز شود (نیازمند ADB؛ فقط گوشی انتخاب‌شده در «گوشی مورد استفاده»؛ صفحه قفل با PIN، الگو یا گذرواژه همچنان از شما می‌خواهد آن را باز کنید)"
    }
  }
}));
