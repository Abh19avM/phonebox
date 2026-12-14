// PhoneBox interface translations for the layout editor's widget list: word search, category chips, recently used and the size and page marks. See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.js.palChipAll": "All",
      "s.js.palChipHere": "On this page",
      "s.js.palChips": "Show widgets by category",
      "s.js.palCount": "{shown} of {total} widgets",
      "s.js.palRecent": "Recently used",
      "s.js.palSize": "{w} × {h}, min {minW} × {minH}",
      "s.js.palOnPages": "On pages: {n}",
      "s.js.palDropHint": "Click a widget to add it in the first free spot, or drag it onto the grid to place it where you drop it.",
      "s.js.palPartial": "No widget has all of these words. Showing {shown} that match some of them."
    }
  },
  "tr": {
    "strings": {
      "s.js.palChipAll": "Tümü",
      "s.js.palChipHere": "Bu sayfada",
      "s.js.palChips": "Widget'ları kategoriye göre göster",
      "s.js.palCount": "{shown} / {total} widget",
      "s.js.palRecent": "Son kullanılanlar",
      "s.js.palSize": "{w} × {h}, en az {minW} × {minH}",
      "s.js.palOnPages": "Sayfalarda: {n}",
      "s.js.palDropHint": "Bir widget'a tıklayarak onu ilk boş yere ekleyin ya da ızgaraya sürükleyerek bıraktığınız yere yerleştirin.",
      "s.js.palPartial": "Hiçbir widget tüm sözcükleri içermiyor. Bazılarına uyan {shown} widget gösteriliyor."
    }
  },
  "de": {
    "strings": {
      "s.js.palChipAll": "Alle",
      "s.js.palChipHere": "Auf dieser Seite",
      "s.js.palChips": "Widgets nach Kategorie anzeigen",
      "s.js.palCount": "{shown} von {total} Widgets",
      "s.js.palRecent": "Zuletzt verwendet",
      "s.js.palSize": "{w} × {h}, mindestens {minW} × {minH}",
      "s.js.palOnPages": "Auf Seiten: {n}",
      "s.js.palDropHint": "Klicken Sie auf ein Widget, um es am ersten freien Platz hinzuzufügen, oder ziehen Sie es auf das Raster, um es dort zu platzieren, wo Sie es loslassen.",
      "s.js.palPartial": "Kein Widget enthält alle Wörter. Angezeigt werden {shown} Widgets, die zu einigen davon passen."
    }
  },
  "fr": {
    "strings": {
      "s.js.palChipAll": "Tous",
      "s.js.palChipHere": "Sur cette page",
      "s.js.palChips": "Afficher les widgets par catégorie",
      "s.js.palCount": "{shown} widgets sur {total}",
      "s.js.palRecent": "Utilisés récemment",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Sur les pages : {n}",
      "s.js.palDropHint": "Cliquez sur un widget pour l'ajouter à la première place libre, ou faites-le glisser sur la grille pour le placer là où vous le déposez.",
      "s.js.palPartial": "Aucun widget ne contient tous les mots. {shown} widgets correspondant à certains d'entre eux sont affichés."
    }
  },
  "es": {
    "strings": {
      "s.js.palChipAll": "Todos",
      "s.js.palChipHere": "En esta página",
      "s.js.palChips": "Mostrar widgets por categoría",
      "s.js.palCount": "{shown} de {total} widgets",
      "s.js.palRecent": "Usados recientemente",
      "s.js.palSize": "{w} × {h}, mín. {minW} × {minH}",
      "s.js.palOnPages": "En páginas: {n}",
      "s.js.palDropHint": "Haz clic en un widget para añadirlo en el primer hueco libre, o arrástralo a la cuadrícula para colocarlo donde lo sueltes.",
      "s.js.palPartial": "Ningún widget contiene todas las palabras. Se muestran {shown} que coinciden con algunas."
    }
  },
  "it": {
    "strings": {
      "s.js.palChipAll": "Tutti",
      "s.js.palChipHere": "In questa pagina",
      "s.js.palChips": "Mostra i widget per categoria",
      "s.js.palCount": "{shown} di {total} widget",
      "s.js.palRecent": "Usati di recente",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Nelle pagine: {n}",
      "s.js.palDropHint": "Fai clic su un widget per aggiungerlo nel primo spazio libero, oppure trascinalo sulla griglia per metterlo dove lo rilasci.",
      "s.js.palPartial": "Nessun widget contiene tutte le parole. Vengono mostrati {shown} widget che ne contengono alcune."
    }
  },
  "pt": {
    "strings": {
      "s.js.palChipAll": "Todos",
      "s.js.palChipHere": "Nesta página",
      "s.js.palChips": "Mostrar widgets por categoria",
      "s.js.palCount": "{shown} de {total} widgets",
      "s.js.palRecent": "Usados recentemente",
      "s.js.palSize": "{w} × {h}, mín. {minW} × {minH}",
      "s.js.palOnPages": "Nas páginas: {n}",
      "s.js.palDropHint": "Clique num widget para o adicionar no primeiro espaço livre, ou arraste-o para a grelha para o colocar onde o largar.",
      "s.js.palPartial": "Nenhum widget contém todas as palavras. A mostrar {shown} que correspondem a algumas."
    }
  },
  "pt-BR": {
    "strings": {
      "s.js.palChipAll": "Todos",
      "s.js.palChipHere": "Nesta página",
      "s.js.palChips": "Mostrar widgets por categoria",
      "s.js.palCount": "{shown} de {total} widgets",
      "s.js.palRecent": "Usados recentemente",
      "s.js.palSize": "{w} × {h}, mín. {minW} × {minH}",
      "s.js.palOnPages": "Nas páginas: {n}",
      "s.js.palDropHint": "Clique em um widget para adicioná-lo no primeiro espaço livre, ou arraste-o para a grade para colocá-lo onde você soltar.",
      "s.js.palPartial": "Nenhum widget contém todas as palavras. Mostrando {shown} que correspondem a algumas."
    }
  },
  "ro": {
    "strings": {
      "s.js.palChipAll": "Toate",
      "s.js.palChipHere": "Pe această pagină",
      "s.js.palChips": "Arată widgeturile pe categorii",
      "s.js.palCount": "{shown} din {total} widgeturi",
      "s.js.palRecent": "Folosite recent",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Pe pagini: {n}",
      "s.js.palDropHint": "Fă clic pe un widget ca să-l adaugi în primul loc liber sau trage-l pe grilă ca să-l pui unde îl eliberezi.",
      "s.js.palPartial": "Niciun widget nu conține toate cuvintele. Sunt afișate {shown} care se potrivesc cu unele dintre ele."
    }
  },
  "nl": {
    "strings": {
      "s.js.palChipAll": "Alles",
      "s.js.palChipHere": "Op deze pagina",
      "s.js.palChips": "Widgets tonen per categorie",
      "s.js.palCount": "{shown} van {total} widgets",
      "s.js.palRecent": "Recent gebruikt",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Op pagina's: {n}",
      "s.js.palDropHint": "Klik op een widget om die op de eerste vrije plek toe te voegen, of sleep hem naar het raster om hem te plaatsen waar je hem loslaat.",
      "s.js.palPartial": "Geen enkele widget bevat alle woorden. {shown} widgets die bij enkele woorden passen worden getoond."
    }
  },
  "pl": {
    "strings": {
      "s.js.palChipAll": "Wszystkie",
      "s.js.palChipHere": "Na tej stronie",
      "s.js.palChips": "Pokaż widgety według kategorii",
      "s.js.palCount": "{shown} z {total} widgetów",
      "s.js.palRecent": "Ostatnio używane",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Na stronach: {n}",
      "s.js.palDropHint": "Kliknij widget, aby dodać go w pierwszym wolnym miejscu, lub przeciągnij go na siatkę, aby umieścić go tam, gdzie go upuścisz.",
      "s.js.palPartial": "Żaden widget nie zawiera wszystkich słów. Pokazano {shown} pasujących do niektórych z nich."
    }
  },
  "ru": {
    "strings": {
      "s.js.palChipAll": "Все",
      "s.js.palChipHere": "На этой странице",
      "s.js.palChips": "Показать виджеты по категориям",
      "s.js.palCount": "{shown} из {total} виджетов",
      "s.js.palRecent": "Недавно использованные",
      "s.js.palSize": "{w} × {h}, мин. {minW} × {minH}",
      "s.js.palOnPages": "На страницах: {n}",
      "s.js.palDropHint": "Нажмите на виджет, чтобы добавить его на первое свободное место, или перетащите его на сетку, чтобы поместить туда, где вы его отпустите.",
      "s.js.palPartial": "Ни один виджет не содержит все слова. Показаны виджеты, подходящие под часть слов: {shown}."
    }
  },
  "el": {
    "strings": {
      "s.js.palChipAll": "Όλα",
      "s.js.palChipHere": "Σε αυτή τη σελίδα",
      "s.js.palChips": "Εμφάνιση widget ανά κατηγορία",
      "s.js.palCount": "{shown} από {total} widget",
      "s.js.palRecent": "Πρόσφατα χρησιμοποιημένα",
      "s.js.palSize": "{w} × {h}, ελάχ. {minW} × {minH}",
      "s.js.palOnPages": "Σε σελίδες: {n}",
      "s.js.palDropHint": "Κάντε κλικ σε ένα widget για να το προσθέσετε στην πρώτη ελεύθερη θέση ή σύρετέ το στο πλέγμα για να το τοποθετήσετε εκεί που θα το αφήσετε.",
      "s.js.palPartial": "Κανένα widget δεν περιέχει όλες τις λέξεις. Εμφανίζονται {shown} που ταιριάζουν με κάποιες από αυτές."
    }
  },
  "vi": {
    "strings": {
      "s.js.palChipAll": "Tất cả",
      "s.js.palChipHere": "Trên trang này",
      "s.js.palChips": "Hiển thị widget theo danh mục",
      "s.js.palCount": "{shown} trên {total} widget",
      "s.js.palRecent": "Dùng gần đây",
      "s.js.palSize": "{w} × {h}, tối thiểu {minW} × {minH}",
      "s.js.palOnPages": "Trên các trang: {n}",
      "s.js.palDropHint": "Nhấp vào một widget để thêm vào chỗ trống đầu tiên, hoặc kéo nó vào lưới để đặt đúng nơi bạn thả.",
      "s.js.palPartial": "Không widget nào chứa mọi từ. Đang hiển thị {shown} widget khớp với một số từ."
    }
  },
  "zh": {
    "strings": {
      "s.js.palChipAll": "全部",
      "s.js.palChipHere": "本页",
      "s.js.palChips": "按类别显示小组件",
      "s.js.palCount": "共 {total} 个小组件，显示 {shown} 个",
      "s.js.palRecent": "最近使用",
      "s.js.palSize": "{w} × {h}，最小 {minW} × {minH}",
      "s.js.palOnPages": "所在页面数：{n}",
      "s.js.palDropHint": "点击小组件，将其添加到第一个空位；或将其拖到网格上，放在松开的位置。",
      "s.js.palPartial": "没有小组件包含所有词语。显示与其中部分词语匹配的 {shown} 个小组件。"
    }
  },
  "ja": {
    "strings": {
      "s.js.palChipAll": "すべて",
      "s.js.palChipHere": "このページ",
      "s.js.palChips": "カテゴリ別にウィジェットを表示",
      "s.js.palCount": "{total} 個中 {shown} 個のウィジェット",
      "s.js.palRecent": "最近使用",
      "s.js.palSize": "{w} × {h}、最小 {minW} × {minH}",
      "s.js.palOnPages": "使用中のページ: {n}",
      "s.js.palDropHint": "ウィジェットをクリックすると最初の空きに追加されます。グリッドにドラッグすると、ドロップした位置に配置されます。",
      "s.js.palPartial": "すべての語を含むウィジェットはありません。一部の語に一致する {shown} 個を表示しています。"
    }
  },
  "ko": {
    "strings": {
      "s.js.palChipAll": "전체",
      "s.js.palChipHere": "이 페이지",
      "s.js.palChips": "카테고리별로 위젯 표시",
      "s.js.palCount": "위젯 {total}개 중 {shown}개",
      "s.js.palRecent": "최근 사용",
      "s.js.palSize": "{w} × {h}, 최소 {minW} × {minH}",
      "s.js.palOnPages": "사용 중인 페이지: {n}",
      "s.js.palDropHint": "위젯을 클릭하면 첫 번째 빈 자리에 추가되고, 그리드로 끌어다 놓으면 놓은 위치에 배치됩니다.",
      "s.js.palPartial": "모든 단어를 포함하는 위젯이 없습니다. 일부 단어와 일치하는 위젯 {shown}개를 표시합니다."
    }
  },
  "id": {
    "strings": {
      "s.js.palChipAll": "Semua",
      "s.js.palChipHere": "Di halaman ini",
      "s.js.palChips": "Tampilkan widget menurut kategori",
      "s.js.palCount": "{shown} dari {total} widget",
      "s.js.palRecent": "Baru digunakan",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Di halaman: {n}",
      "s.js.palDropHint": "Klik widget untuk menambahkannya di tempat kosong pertama, atau seret ke kisi untuk menempatkannya di tempat Anda melepaskannya.",
      "s.js.palPartial": "Tidak ada widget yang memuat semua kata. Menampilkan {shown} widget yang cocok dengan sebagian kata."
    }
  },
  "th": {
    "strings": {
      "s.js.palChipAll": "ทั้งหมด",
      "s.js.palChipHere": "ในหน้านี้",
      "s.js.palChips": "แสดงวิดเจ็ตตามหมวดหมู่",
      "s.js.palCount": "{shown} จาก {total} วิดเจ็ต",
      "s.js.palRecent": "ใช้ล่าสุด",
      "s.js.palSize": "{w} × {h} ขั้นต่ำ {minW} × {minH}",
      "s.js.palOnPages": "ในหน้า: {n}",
      "s.js.palDropHint": "คลิกวิดเจ็ตเพื่อเพิ่มลงในตำแหน่งว่างแรก หรือลากไปวางบนตารางเพื่อวางในตำแหน่งที่ปล่อย",
      "s.js.palPartial": "ไม่มีวิดเจ็ตที่มีครบทุกคำ แสดง {shown} รายการที่ตรงกับบางคำ"
    }
  },
  "uk": {
    "strings": {
      "s.js.palChipAll": "Усі",
      "s.js.palChipHere": "На цій сторінці",
      "s.js.palChips": "Показувати віджети за категоріями",
      "s.js.palCount": "{shown} з {total} віджетів",
      "s.js.palRecent": "Нещодавно використані",
      "s.js.palSize": "{w} × {h}, мін. {minW} × {minH}",
      "s.js.palOnPages": "На сторінках: {n}",
      "s.js.palDropHint": "Натисніть віджет, щоб додати його на перше вільне місце, або перетягніть його на сітку, щоб розмістити там, де ви його відпустите.",
      "s.js.palPartial": "Жоден віджет не містить усіх слів. Показано {shown} віджетів, що відповідають частині слів."
    }
  },
  "hi": {
    "strings": {
      "s.js.palChipAll": "सभी",
      "s.js.palChipHere": "इस पेज पर",
      "s.js.palChips": "श्रेणी के अनुसार विजेट दिखाएँ",
      "s.js.palCount": "{total} में से {shown} विजेट",
      "s.js.palRecent": "हाल में उपयोग किए गए",
      "s.js.palSize": "{w} × {h}, न्यूनतम {minW} × {minH}",
      "s.js.palOnPages": "इन पेजों पर: {n}",
      "s.js.palDropHint": "किसी विजेट पर क्लिक करके उसे पहली खाली जगह में जोड़ें, या उसे ग्रिड पर खींचकर जहाँ छोड़ें वहाँ रखें।",
      "s.js.palPartial": "किसी विजेट में सभी शब्द नहीं हैं। कुछ शब्दों से मेल खाते {shown} विजेट दिखाए जा रहे हैं।"
    }
  },
  "cs": {
    "strings": {
      "s.js.palChipAll": "Vše",
      "s.js.palChipHere": "Na této stránce",
      "s.js.palChips": "Zobrazit widgety podle kategorie",
      "s.js.palCount": "{shown} z {total} widgetů",
      "s.js.palRecent": "Naposledy použité",
      "s.js.palSize": "{w} × {h}, min. {minW} × {minH}",
      "s.js.palOnPages": "Na stránkách: {n}",
      "s.js.palDropHint": "Kliknutím na widget ho přidáte na první volné místo, nebo ho přetáhněte na mřížku a umístěte tam, kde ho pustíte.",
      "s.js.palPartial": "Žádný widget neobsahuje všechna slova. Zobrazeno {shown} widgetů, které odpovídají některým z nich."
    }
  },
  "ar": {
    "strings": {
      "s.js.palChipAll": "الكل",
      "s.js.palChipHere": "في هذه الصفحة",
      "s.js.palChips": "عرض عناصر الواجهة حسب الفئة",
      "s.js.palCount": "{shown} من {total} من عناصر الواجهة",
      "s.js.palRecent": "المستخدمة مؤخرًا",
      "s.js.palSize": "{w} × {h}، الحد الأدنى {minW} × {minH}",
      "s.js.palOnPages": "في الصفحات: {n}",
      "s.js.palDropHint": "انقر على عنصر واجهة لإضافته في أول مكان فارغ، أو اسحبه إلى الشبكة لوضعه حيث تفلته.",
      "s.js.palPartial": "لا يحتوي أي عنصر واجهة على كل الكلمات. يتم عرض {shown} عنصر يطابق بعضها."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.js.palChipAll": "全部",
      "s.js.palChipHere": "此頁面",
      "s.js.palChips": "依類別顯示部件",
      "s.js.palCount": "共 {total} 個部件，顯示 {shown} 個",
      "s.js.palRecent": "最近使用",
      "s.js.palSize": "{w} × {h}，最小 {minW} × {minH}",
      "s.js.palOnPages": "所在頁面數：{n}",
      "s.js.palDropHint": "點擊部件即可新增到第一個空位，或將其拖曳到格線上，放在放開的位置。",
      "s.js.palPartial": "沒有部件包含所有詞語。顯示符合其中部分詞語的 {shown} 個部件。"
    }
  },
  "fa": {
    "strings": {
      "s.js.palChipAll": "همه",
      "s.js.palChipHere": "در این صفحه",
      "s.js.palChips": "نمایش ویجت‌ها بر اساس دسته",
      "s.js.palCount": "{shown} از {total} ویجت",
      "s.js.palRecent": "اخیراً استفاده‌شده",
      "s.js.palSize": "{w} × {h}، حداقل {minW} × {minH}",
      "s.js.palOnPages": "در صفحه‌ها: {n}",
      "s.js.palDropHint": "برای افزودن ویجت در اولین جای خالی روی آن کلیک کنید، یا آن را روی شبکه بکشید تا همان‌جا که رها می‌کنید قرار بگیرد.",
      "s.js.palPartial": "هیچ ویجتی همهٔ واژه‌ها را ندارد. {shown} ویجت که با برخی از آن‌ها مطابقت دارند نمایش داده می‌شود."
    }
  }
}));
