// Development servers widget: its state labels and its view and card colour options. Running, Starting and Failed to
// start are left out where i18n.js already has them, so this file does not change their wording in other widgets.
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": { "catalog": {"Custom card colours": "Custom card colours", "Running card colour": "Running card colour", "Stopped card colour": "Stopped card colour"} },
  "tr": {
    "panel": {"Running": "Çalışıyor", "Starting": "Başlatılıyor", "Failed to start": "Başlatılamadı", "Stopping": "Durduruluyor", "Not started": "Başlatılmadı", "Stopped": "Durdu", "Stopped (Exit code {code})": "Durdu (Çıkış kodu {code})", "Stopped (Timed out)": "Durdu (Zaman aşımı)"},
    "catalog": {"Custom card colours": "Özel kart renkleri", "Running card colour": "Çalışan kart rengi", "Stopped card colour": "Duran kart rengi"}
  },
  "de": {
    "panel": {"Running": "Läuft", "Starting": "Wird gestartet", "Failed to start": "Start fehlgeschlagen", "Stopping": "Wird beendet", "Not started": "Nicht gestartet", "Stopped": "Beendet", "Stopped (Exit code {code})": "Beendet (Exit-Code {code})", "Stopped (Timed out)": "Beendet (Zeitüberschreitung)"},
    "catalog": {"Custom card colours": "Eigene Kartenfarben", "Running card colour": "Kartenfarbe: läuft", "Stopped card colour": "Kartenfarbe: beendet"}
  },
  "fr": {
    "panel": {"Running": "En cours", "Starting": "Démarrage", "Failed to start": "Échec du démarrage", "Stopping": "Arrêt en cours", "Not started": "Non démarré", "Stopped": "Arrêté", "Stopped (Exit code {code})": "Arrêté (code de sortie {code})", "Stopped (Timed out)": "Arrêté (délai dépassé)"},
    "catalog": {"Custom card colours": "Couleurs de carte personnalisées", "Running card colour": "Couleur de la carte en marche", "Stopped card colour": "Couleur de la carte arrêtée"}
  },
  "es": {
    "panel": {"Running": "En ejecución", "Starting": "Iniciando", "Failed to start": "No se pudo iniciar", "Stopping": "Deteniendo", "Not started": "Sin iniciar", "Stopped": "Detenido", "Stopped (Exit code {code})": "Detenido (código de salida {code})", "Stopped (Timed out)": "Detenido (tiempo agotado)"},
    "catalog": {"Custom card colours": "Colores de tarjeta personalizados", "Running card colour": "Color de tarjeta en ejecución", "Stopped card colour": "Color de tarjeta detenida"}
  },
  "it": {
    "panel": {"Running": "In esecuzione", "Starting": "Avvio in corso", "Failed to start": "Avvio non riuscito", "Stopping": "Arresto in corso", "Not started": "Non avviato", "Stopped": "Arrestato", "Stopped (Exit code {code})": "Arrestato (codice di uscita {code})", "Stopped (Timed out)": "Arrestato (tempo scaduto)"},
    "catalog": {"Custom card colours": "Colori delle schede personalizzati", "Running card colour": "Colore scheda in esecuzione", "Stopped card colour": "Colore scheda arrestata"}
  },
  "pt": {
    "panel": {"Running": "Em execução", "Starting": "A iniciar", "Failed to start": "Falha ao iniciar", "Stopping": "A parar", "Not started": "Não iniciado", "Stopped": "Parado", "Stopped (Exit code {code})": "Parado (código de saída {code})", "Stopped (Timed out)": "Parado (tempo esgotado)"},
    "catalog": {"Custom card colours": "Cores de cartão personalizadas", "Running card colour": "Cor do cartão em execução", "Stopped card colour": "Cor do cartão parado"}
  },
  "pt-BR": {
    "panel": {"Stopping": "Parando", "Not started": "Não iniciado", "Stopped": "Parado", "Stopped (Exit code {code})": "Parado (código de saída {code})", "Stopped (Timed out)": "Parado (tempo esgotado)"},
    "catalog": {"Custom card colours": "Cores personalizadas dos cartões", "Running card colour": "Cor do cartão em execução", "Stopped card colour": "Cor do cartão parado"}
  },
  "ro": {
    "panel": {"Running": "Rulează", "Starting": "Se pornește", "Failed to start": "Pornirea a eșuat", "Stopping": "Se oprește", "Not started": "Nepornit", "Stopped": "Oprit", "Stopped (Exit code {code})": "Oprit (cod de ieșire {code})", "Stopped (Timed out)": "Oprit (timp expirat)"},
    "catalog": {"Custom card colours": "Culori personalizate pentru carduri", "Running card colour": "Culoarea cardului care rulează", "Stopped card colour": "Culoarea cardului oprit"}
  },
  "nl": {
    "panel": {"Running": "Actief", "Starting": "Wordt gestart", "Failed to start": "Starten mislukt", "Stopping": "Wordt gestopt", "Not started": "Niet gestart", "Stopped": "Gestopt", "Stopped (Exit code {code})": "Gestopt (afsluitcode {code})", "Stopped (Timed out)": "Gestopt (time-out)"},
    "catalog": {"Custom card colours": "Eigen kaartkleuren", "Running card colour": "Kaartkleur bij actief", "Stopped card colour": "Kaartkleur bij gestopt"}
  },
  "pl": {
    "panel": {"Running": "Działa", "Starting": "Uruchamianie", "Failed to start": "Nie udało się uruchomić", "Stopping": "Zatrzymywanie", "Not started": "Nie uruchomiono", "Stopped": "Zatrzymany", "Stopped (Exit code {code})": "Zatrzymany (kod wyjścia {code})", "Stopped (Timed out)": "Zatrzymany (przekroczono czas)"},
    "catalog": {"Custom card colours": "Własne kolory kart", "Running card colour": "Kolor karty: działa", "Stopped card colour": "Kolor karty: zatrzymany"}
  },
  "ru": {
    "panel": {"Stopping": "Останавливается", "Not started": "Не запущен", "Stopped": "Остановлен", "Stopped (Exit code {code})": "Остановлен (код выхода {code})", "Stopped (Timed out)": "Остановлен (истекло время)"},
    "catalog": {"Custom card colours": "Свои цвета карточек", "Running card colour": "Цвет работающей карточки", "Stopped card colour": "Цвет остановленной карточки"}
  },
  "el": {
    "panel": {"Running": "Εκτελείται", "Starting": "Γίνεται εκκίνηση", "Failed to start": "Αποτυχία εκκίνησης", "Stopping": "Γίνεται διακοπή", "Not started": "Δεν ξεκίνησε", "Stopped": "Σταμάτησε", "Stopped (Exit code {code})": "Σταμάτησε (κωδικός εξόδου {code})", "Stopped (Timed out)": "Σταμάτησε (λήξη χρόνου)"},
    "catalog": {"Custom card colours": "Προσαρμοσμένα χρώματα καρτών", "Running card colour": "Χρώμα κάρτας σε λειτουργία", "Stopped card colour": "Χρώμα κάρτας που σταμάτησε"}
  },
  "vi": {
    "panel": {"Stopping": "Đang dừng", "Not started": "Chưa khởi động", "Stopped": "Đã dừng", "Stopped (Exit code {code})": "Đã dừng (mã thoát {code})", "Stopped (Timed out)": "Đã dừng (hết thời gian)"},
    "catalog": {"Custom card colours": "Màu thẻ tùy chỉnh", "Running card colour": "Màu thẻ đang chạy", "Stopped card colour": "Màu thẻ đã dừng"}
  },
  "zh": {
    "panel": {"Stopping": "正在停止", "Not started": "未启动", "Stopped": "已停止", "Stopped (Exit code {code})": "已停止（退出代码 {code}）", "Stopped (Timed out)": "已停止（超时）"},
    "catalog": {"Custom card colours": "自定义卡片颜色", "Running card colour": "运行中卡片颜色", "Stopped card colour": "已停止卡片颜色"}
  },
  "ja": {
    "panel": {"Running": "実行中", "Starting": "起動中", "Failed to start": "起動に失敗しました", "Stopping": "停止処理中", "Not started": "未起動", "Stopped": "停止済み", "Stopped (Exit code {code})": "停止済み（終了コード {code}）", "Stopped (Timed out)": "停止済み（タイムアウト）"},
    "catalog": {"Custom card colours": "カードの色をカスタマイズ", "Running card colour": "実行中カードの色", "Stopped card colour": "停止済みカードの色"}
  },
  "ko": {
    "panel": {"Running": "실행 중", "Starting": "시작 중", "Failed to start": "시작 실패", "Stopping": "중지 중", "Not started": "시작 안 됨", "Stopped": "중지됨", "Stopped (Exit code {code})": "중지됨 (종료 코드 {code})", "Stopped (Timed out)": "중지됨 (시간 초과)"},
    "catalog": {"Custom card colours": "사용자 지정 카드 색상", "Running card colour": "실행 중 카드 색상", "Stopped card colour": "중지된 카드 색상"}
  },
  "id": {
    "panel": {"Running": "Berjalan", "Starting": "Memulai", "Failed to start": "Gagal dimulai", "Stopping": "Menghentikan", "Not started": "Belum dimulai", "Stopped": "Berhenti", "Stopped (Exit code {code})": "Berhenti (kode keluar {code})", "Stopped (Timed out)": "Berhenti (waktu habis)"},
    "catalog": {"Custom card colours": "Warna kartu khusus", "Running card colour": "Warna kartu saat berjalan", "Stopped card colour": "Warna kartu saat berhenti"}
  },
  "th": {
    "panel": {"Running": "กำลังทำงาน", "Starting": "กำลังเริ่ม", "Failed to start": "เริ่มไม่สำเร็จ", "Stopping": "กำลังหยุด", "Not started": "ยังไม่เริ่ม", "Stopped": "หยุดแล้ว", "Stopped (Exit code {code})": "หยุดแล้ว (รหัสออก {code})", "Stopped (Timed out)": "หยุดแล้ว (หมดเวลา)"},
    "catalog": {"Custom card colours": "กำหนดสีการ์ดเอง", "Running card colour": "สีการ์ดขณะทำงาน", "Stopped card colour": "สีการ์ดเมื่อหยุด"}
  },
  "uk": {
    "panel": {"Running": "Працює", "Starting": "Запускається", "Failed to start": "Не вдалося запустити", "Stopping": "Зупиняється", "Not started": "Не запущено", "Stopped": "Зупинено", "Stopped (Exit code {code})": "Зупинено (код виходу {code})", "Stopped (Timed out)": "Зупинено (час вичерпано)"},
    "catalog": {"Custom card colours": "Власні кольори карток", "Running card colour": "Колір картки, що працює", "Stopped card colour": "Колір зупиненої картки"}
  },
  "hi": {
    "panel": {"Running": "चल रहा है", "Starting": "शुरू हो रहा है", "Failed to start": "शुरू नहीं हो सका", "Stopping": "रोका जा रहा है", "Not started": "शुरू नहीं हुआ", "Stopped": "रुका हुआ", "Stopped (Exit code {code})": "रुका हुआ (एग्ज़िट कोड {code})", "Stopped (Timed out)": "रुका हुआ (समय समाप्त)"},
    "catalog": {"Custom card colours": "कार्ड के अपने रंग", "Running card colour": "चल रहे कार्ड का रंग", "Stopped card colour": "रुके हुए कार्ड का रंग"}
  },
  "cs": {
    "panel": {"Running": "Běží", "Starting": "Spouští se", "Failed to start": "Spuštění selhalo", "Stopping": "Zastavuje se", "Not started": "Nespuštěno", "Stopped": "Zastaveno", "Stopped (Exit code {code})": "Zastaveno (návratový kód {code})", "Stopped (Timed out)": "Zastaveno (vypršel čas)"},
    "catalog": {"Custom card colours": "Vlastní barvy karet", "Running card colour": "Barva běžící karty", "Stopped card colour": "Barva zastavené karty"}
  },
  "ar": {
    "panel": {"Running": "قيد التشغيل", "Starting": "جارٍ البدء", "Failed to start": "تعذّر البدء", "Stopping": "جارٍ الإيقاف", "Not started": "لم يبدأ", "Stopped": "متوقف", "Stopped (Exit code {code})": "متوقف (رمز الخروج {code})", "Stopped (Timed out)": "متوقف (انتهت المهلة)"},
    "catalog": {"Custom card colours": "ألوان مخصصة للبطاقات", "Running card colour": "لون البطاقة قيد التشغيل", "Stopped card colour": "لون البطاقة المتوقفة"}
  },
  "zh-Hant": {
    "panel": {"Running": "執行中", "Starting": "正在啟動", "Failed to start": "啟動失敗", "Stopping": "正在停止", "Not started": "未啟動", "Stopped": "已停止", "Stopped (Exit code {code})": "已停止（結束代碼 {code}）", "Stopped (Timed out)": "已停止（逾時）"},
    "catalog": {"Custom card colours": "自訂卡片顏色", "Running card colour": "執行中卡片顏色", "Stopped card colour": "已停止卡片顏色"}
  },
  "fa": {
    "panel": {"Running": "در حال اجرا", "Starting": "در حال شروع", "Failed to start": "شروع نشد", "Stopping": "در حال توقف", "Not started": "شروع نشده", "Stopped": "متوقف شد", "Stopped (Exit code {code})": "متوقف شد (کد خروج {code})", "Stopped (Timed out)": "متوقف شد (پایان مهلت)"},
    "catalog": {"Custom card colours": "رنگ‌های سفارشی کارت", "Running card colour": "رنگ کارت در حال اجرا", "Stopped card colour": "رنگ کارت متوقف‌شده"}
  }
}));
