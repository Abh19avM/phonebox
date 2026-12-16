'use strict';
// PhoneBox interface translations for Kiro: its card in Settings (sessions, titles, conversation), the provider name in
// the widget catalog (a product name, the same in every language) and the labels of a Kiro session's details on the
// panel. See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.kiro.title": "Kiro sessions",
      "s.kiro.hint": "Show recent Kiro sessions (IDE and CLI) on the AI sessions widget (off by default). Kiro keeps them under ~/.kiro/sessions, and a running Kiro holds a lease on each one it has open (~/.kiro/session-leases). The row shows the workspace folder, the status (working, waiting for an approval, idle), the model, the credits the session used and how full its context is; prompts, replies and tool arguments stay off the row. Kiro's plan usage (credits used of the month's limit) is the \"Kiro\" provider of the AI quotas widgets, read from the IDE's own log.",
      "s.kiro.sessions": "Show Kiro sessions",
      "s.kiro.shareSessionTitles": "Show Kiro session titles on the phone (Kiro writes a title for each chat)",
      "s.kiro.shareConversation": "Show the conversation on the phone (your recent prompts, Kiro's replies and the names of its last steps, read from the session's messages.jsonl when you open a session)"
    }
  },
  "tr": {
    "strings": {
      "s.kiro.title": "Kiro oturumları",
      "s.kiro.hint": "Son Kiro oturumlarını (IDE ve CLI) yapay zekâ oturumları widget'ında göster (varsayılan olarak kapalı). Kiro bunları ~/.kiro/sessions altında tutar ve çalışan bir Kiro, açık tuttuğu her oturum için bir kira kaydı bırakır (~/.kiro/session-leases). Satırda çalışma alanı klasörü, durum (çalışıyor, onay bekliyor, boşta), model, oturumun harcadığı krediler ve bağlamın ne kadar dolu olduğu görünür; istemler, yanıtlar ve araç bağımsız değişkenleri satırda yer almaz. Kiro planının kullanımı (ayın sınırından harcanan krediler), yapay zekâ kotaları widget'larındaki \"Kiro\" sağlayıcısıdır ve IDE'nin kendi günlüğünden okunur.",
      "s.kiro.sessions": "Kiro oturumlarını göster",
      "s.kiro.shareSessionTitles": "Kiro oturum başlıklarını telefonda göster (Kiro her sohbet için bir başlık yazar)",
      "s.kiro.shareConversation": "Konuşmayı telefonda göster (son istemleriniz, Kiro'nun yanıtları ve son adımlarının adları; bir oturumu açtığınızda oturumun messages.jsonl dosyasından okunur)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Oturum kredileri",
      "Context used": "Kullanılan bağlam",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Krediler bu oturuma aittir; planın kullanımı yapay zekâ kotaları widget'ındadır.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Konuşma kapalı. Ayarlar › Genel › Kiro oturumları › Konuşmayı telefonda göster bölümünden açın."
    }
  },
  "de": {
    "strings": {
      "s.kiro.title": "Kiro-Sitzungen",
      "s.kiro.hint": "Aktuelle Kiro-Sitzungen (IDE und CLI) im Widget für KI-Sitzungen anzeigen (standardmäßig aus). Kiro speichert sie unter ~/.kiro/sessions, und ein laufendes Kiro hält für jede geöffnete Sitzung eine Lease (~/.kiro/session-leases). Die Zeile zeigt den Workspace-Ordner, den Status (arbeitet, wartet auf eine Freigabe, bereit), das Modell, die von der Sitzung verbrauchten Credits und wie voll ihr Kontext ist; Prompts, Antworten und Tool-Argumente erscheinen nicht in der Zeile. Die Nutzung des Kiro-Plans (verbrauchte Credits vom Monatslimit) ist der Anbieter „Kiro“ der Widgets für KI-Kontingente und wird aus dem eigenen Log der IDE gelesen.",
      "s.kiro.sessions": "Kiro-Sitzungen anzeigen",
      "s.kiro.shareSessionTitles": "Titel der Kiro-Sitzungen auf dem Telefon anzeigen (Kiro schreibt für jeden Chat einen Titel)",
      "s.kiro.shareConversation": "Die Konversation auf dem Telefon anzeigen (Ihre letzten Prompts, die Antworten von Kiro und die Namen seiner letzten Schritte, aus der messages.jsonl der Sitzung gelesen, wenn Sie eine Sitzung öffnen)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Sitzungs-Credits",
      "Context used": "Genutzter Kontext",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Die Credits gelten für diese Sitzung; die Nutzung des Plans steht im Widget für KI-Kontingente.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Die Konversation ist aus. Schalten Sie sie in Einstellungen › Allgemein › Kiro-Sitzungen › Die Konversation auf dem Telefon anzeigen ein."
    }
  },
  "fr": {
    "strings": {
      "s.kiro.title": "Sessions Kiro",
      "s.kiro.hint": "Afficher les sessions Kiro récentes (IDE et CLI) dans le widget des sessions IA (désactivé par défaut). Kiro les conserve dans ~/.kiro/sessions, et un Kiro en cours d'exécution pose un bail sur chaque session qu'il a ouverte (~/.kiro/session-leases). La ligne affiche le dossier de l'espace de travail, l'état (en cours, en attente d'une approbation, inactif), le modèle, les crédits utilisés par la session et le remplissage de son contexte ; les invites, les réponses et les arguments des outils n'apparaissent pas sur la ligne. L'utilisation du forfait Kiro (crédits utilisés sur la limite du mois) est le fournisseur « Kiro » des widgets de quotas IA, lu dans le journal de l'IDE lui-même.",
      "s.kiro.sessions": "Afficher les sessions Kiro",
      "s.kiro.shareSessionTitles": "Afficher les titres des sessions Kiro sur le téléphone (Kiro écrit un titre pour chaque discussion)",
      "s.kiro.shareConversation": "Afficher la conversation sur le téléphone (vos dernières invites, les réponses de Kiro et les noms de ses dernières étapes, lus dans le messages.jsonl de la session quand vous l'ouvrez)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Crédits de la session",
      "Context used": "Contexte utilisé",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Les crédits concernent cette session ; l'utilisation du forfait figure dans le widget des quotas IA.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "La conversation est désactivée. Activez-la dans Paramètres › Général › Sessions Kiro › Afficher la conversation sur le téléphone."
    }
  },
  "es": {
    "strings": {
      "s.kiro.title": "Sesiones de Kiro",
      "s.kiro.hint": "Muestra las sesiones recientes de Kiro (IDE y CLI) en el widget de sesiones de IA (desactivado por defecto). Kiro las guarda en ~/.kiro/sessions, y cada Kiro en marcha mantiene una concesión sobre cada sesión que tiene abierta (~/.kiro/session-leases). La fila muestra la carpeta del espacio de trabajo, el estado (trabajando, esperando una aprobación, inactiva), el modelo, los créditos que ha gastado la sesión y lo lleno que está su contexto; los prompts, las respuestas y los argumentos de las herramientas no salen en la fila. El uso del plan de Kiro (créditos gastados del límite del mes) es el proveedor \"Kiro\" de los widgets de cuotas de IA, leído del propio log del IDE.",
      "s.kiro.sessions": "Mostrar las sesiones de Kiro",
      "s.kiro.shareSessionTitles": "Mostrar los títulos de las sesiones de Kiro en el teléfono (Kiro escribe un título para cada chat)",
      "s.kiro.shareConversation": "Mostrar la conversación en el teléfono (tus últimos prompts, las respuestas de Kiro y los nombres de sus últimos pasos, leídos del messages.jsonl de la sesión al abrirla)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Créditos de la sesión",
      "Context used": "Contexto usado",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Los créditos son de esta sesión; el uso del plan está en el widget de cuotas de IA.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "La conversación está desactivada. Actívala en Ajustes › General › Sesiones de Kiro › Mostrar la conversación en el teléfono."
    }
  },
  "it": {
    "strings": {
      "s.kiro.title": "Sessioni di Kiro",
      "s.kiro.hint": "Mostra le sessioni recenti di Kiro (IDE e CLI) nel widget delle sessioni IA (disattivato per impostazione predefinita). Kiro le conserva in ~/.kiro/sessions e ogni Kiro in esecuzione tiene un lease su ogni sessione aperta (~/.kiro/session-leases). La riga mostra la cartella dello spazio di lavoro, lo stato (al lavoro, in attesa di un'approvazione, inattivo), il modello, i crediti usati dalla sessione e quanto è pieno il suo contesto; prompt, risposte e argomenti degli strumenti restano fuori dalla riga. L'utilizzo del piano Kiro (crediti usati del limite del mese) è il fornitore \"Kiro\" dei widget delle quote IA, letto dal log dell'IDE stesso.",
      "s.kiro.sessions": "Mostra le sessioni di Kiro",
      "s.kiro.shareSessionTitles": "Mostra i titoli delle sessioni di Kiro sul telefono (Kiro scrive un titolo per ogni chat)",
      "s.kiro.shareConversation": "Mostra la conversazione sul telefono (i tuoi ultimi prompt, le risposte di Kiro e i nomi dei suoi ultimi passaggi, letti dal messages.jsonl della sessione quando la apri)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Crediti della sessione",
      "Context used": "Contesto usato",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "I crediti sono di questa sessione; l'utilizzo del piano è nel widget delle quote IA.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "La conversazione è disattivata. Attivala in Impostazioni › Generale › Sessioni di Kiro › Mostra la conversazione sul telefono."
    }
  },
  "pt": {
    "strings": {
      "s.kiro.title": "Sessões do Kiro",
      "s.kiro.hint": "Mostrar as sessões recentes do Kiro (IDE e CLI) no widget de sessões de IA (desativado por predefinição). O Kiro guarda-as em ~/.kiro/sessions, e um Kiro em execução mantém uma concessão sobre cada sessão que tem aberta (~/.kiro/session-leases). A linha mostra a pasta do espaço de trabalho, o estado (a trabalhar, à espera de uma aprovação, inativo), o modelo, os créditos que a sessão gastou e quão cheio está o contexto; prompts, respostas e argumentos de ferramentas ficam fora da linha. A utilização do plano do Kiro (créditos gastos do limite do mês) é o fornecedor \"Kiro\" dos widgets de quotas de IA, lida do próprio registo do IDE.",
      "s.kiro.sessions": "Mostrar sessões do Kiro",
      "s.kiro.shareSessionTitles": "Mostrar os títulos das sessões do Kiro no telemóvel (o Kiro escreve um título para cada chat)",
      "s.kiro.shareConversation": "Mostrar a conversa no telemóvel (os seus prompts recentes, as respostas do Kiro e os nomes dos últimos passos, lidos do messages.jsonl da sessão quando a abre)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Créditos da sessão",
      "Context used": "Contexto usado",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Os créditos são desta sessão; a utilização do plano está no widget de quotas de IA.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "A conversa está desativada. Ative-a em Definições › Geral › Sessões do Kiro › Mostrar a conversa no telemóvel."
    }
  },
  "pt-BR": {
    "strings": {
      "s.kiro.title": "Sessões do Kiro",
      "s.kiro.hint": "Mostrar as sessões recentes do Kiro (IDE e CLI) no widget de sessões de IA (desativado por padrão). O Kiro as guarda em ~/.kiro/sessions, e um Kiro em execução mantém uma concessão em cada sessão que tem aberta (~/.kiro/session-leases). A linha mostra a pasta do workspace, o status (trabalhando, aguardando uma aprovação, ocioso), o modelo, os créditos que a sessão usou e o quanto o contexto está cheio; prompts, respostas e argumentos de ferramentas ficam fora da linha. O uso do plano do Kiro (créditos usados do limite do mês) é o provedor \"Kiro\" dos widgets de cotas de IA, lido do próprio log do IDE.",
      "s.kiro.sessions": "Mostrar sessões do Kiro",
      "s.kiro.shareSessionTitles": "Mostrar os títulos das sessões do Kiro no celular (o Kiro escreve um título para cada chat)",
      "s.kiro.shareConversation": "Mostrar a conversa no celular (seus prompts recentes, as respostas do Kiro e os nomes dos últimos passos, lidos do messages.jsonl da sessão quando você a abre)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Créditos da sessão",
      "Context used": "Contexto usado",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Os créditos são desta sessão; o uso do plano está no widget de cotas de IA.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "A conversa está desligada. Ative em Configurações › Geral › Sessões do Kiro › Mostrar a conversa no celular."
    }
  },
  "ro": {
    "strings": {
      "s.kiro.title": "Sesiuni Kiro",
      "s.kiro.hint": "Arată sesiunile Kiro recente (IDE și CLI) în widgetul de sesiuni AI (dezactivat implicit). Kiro le păstrează în ~/.kiro/sessions, iar un Kiro pornit ține o rezervare pe fiecare sesiune deschisă (~/.kiro/session-leases). Rândul arată folderul spațiului de lucru, starea (lucrează, așteaptă o aprobare, inactivă), modelul, creditele folosite de sesiune și cât de plin este contextul; prompturile, răspunsurile și argumentele instrumentelor nu apar pe rând. Utilizarea planului Kiro (creditele folosite din limita lunii) este furnizorul „Kiro” al widgeturilor de cote AI, citită din jurnalul propriu al IDE-ului.",
      "s.kiro.sessions": "Arată sesiunile Kiro",
      "s.kiro.shareSessionTitles": "Arată titlurile sesiunilor Kiro pe telefon (Kiro scrie un titlu pentru fiecare chat)",
      "s.kiro.shareConversation": "Afișează conversația pe telefon (prompturile tale recente, răspunsurile lui Kiro și numele ultimilor pași, citite din messages.jsonl al sesiunii când o deschizi)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Credite sesiune",
      "Context used": "Context folosit",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Creditele sunt pentru această sesiune; utilizarea planului este în widgetul de cote AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Conversația este dezactivată. Activeaz-o în Setări › General › Sesiuni Kiro › Afișează conversația pe telefon."
    }
  },
  "nl": {
    "strings": {
      "s.kiro.title": "Kiro-sessies",
      "s.kiro.hint": "Recente Kiro-sessies (IDE en CLI) tonen in de widget AI-sessies (standaard uit). Kiro bewaart ze onder ~/.kiro/sessions, en een draaiende Kiro houdt een lease op elke sessie die hij open heeft (~/.kiro/session-leases). De rij toont de werkmap, de status (bezig, wacht op een goedkeuring, inactief), het model, de credits die de sessie heeft gebruikt en hoe vol de context is; prompts, antwoorden en toolargumenten blijven buiten de rij. Het gebruik van het Kiro-abonnement (gebruikte credits van de maandlimiet) is de provider \"Kiro\" van de AI-quotawidgets, gelezen uit het eigen logboek van de IDE.",
      "s.kiro.sessions": "Kiro-sessies tonen",
      "s.kiro.shareSessionTitles": "Titels van Kiro-sessies op de telefoon tonen (Kiro schrijft een titel voor elke chat)",
      "s.kiro.shareConversation": "Het gesprek op de telefoon tonen (je recente prompts, de antwoorden van Kiro en de namen van de laatste stappen, gelezen uit de messages.jsonl van de sessie wanneer je die opent)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Sessiecredits",
      "Context used": "Gebruikte context",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "De credits gelden voor deze sessie; het gebruik van het abonnement staat in de widget AI-quota.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Het gesprek is uitgeschakeld. Schakel het in via Instellingen › Algemeen › Kiro-sessies › Het gesprek op de telefoon tonen."
    }
  },
  "pl": {
    "strings": {
      "s.kiro.title": "Sesje Kiro",
      "s.kiro.hint": "Pokazuj ostatnie sesje Kiro (IDE i CLI) w widżecie sesji AI (domyślnie wyłączone). Kiro przechowuje je w ~/.kiro/sessions, a uruchomione Kiro trzyma dzierżawę każdej otwartej sesji (~/.kiro/session-leases). Wiersz pokazuje folder obszaru roboczego, stan (pracuje, czeka na zatwierdzenie, bezczynna), model, kredyty zużyte przez sesję i stopień zapełnienia kontekstu; prompty, odpowiedzi i argumenty narzędzi nie trafiają do wiersza. Wykorzystanie planu Kiro (kredyty zużyte z miesięcznego limitu) to dostawca „Kiro” w widżetach limitów AI, odczytywany z własnego dziennika IDE.",
      "s.kiro.sessions": "Pokazuj sesje Kiro",
      "s.kiro.shareSessionTitles": "Pokazuj tytuły sesji Kiro na telefonie (Kiro pisze tytuł dla każdego czatu)",
      "s.kiro.shareConversation": "Pokazuj konwersację na telefonie (Twoje ostatnie prompty, odpowiedzi Kiro i nazwy ostatnich kroków, odczytywane z pliku messages.jsonl sesji, gdy ją otworzysz)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Kredyty sesji",
      "Context used": "Użyty kontekst",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Kredyty dotyczą tej sesji; wykorzystanie planu jest w widżecie limitów AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Konwersacja jest wyłączona. Włącz ją w Ustawieniach › Ogólne › Sesje Kiro › Pokazuj konwersację na telefonie."
    }
  },
  "ru": {
    "strings": {
      "s.kiro.title": "Сеансы Kiro",
      "s.kiro.hint": "Показывать недавние сеансы Kiro (IDE и CLI) в виджете сеансов ИИ (по умолчанию выключено). Kiro хранит их в ~/.kiro/sessions, а запущенный Kiro держит аренду на каждом открытом сеансе (~/.kiro/session-leases). В строке видны папка рабочей области, состояние (работает, ждёт подтверждения, простаивает), модель, кредиты, потраченные сеансом, и заполненность контекста; запросы, ответы и аргументы инструментов в строку не попадают. Расход тарифа Kiro (потраченные кредиты из месячного лимита) — это поставщик «Kiro» в виджетах квот ИИ, он читается из собственного журнала IDE.",
      "s.kiro.sessions": "Показывать сеансы Kiro",
      "s.kiro.shareSessionTitles": "Показывать названия сеансов Kiro на телефоне (Kiro пишет название для каждого чата)",
      "s.kiro.shareConversation": "Показывать переписку на телефоне (ваши недавние запросы, ответы Kiro и названия его последних шагов; читается из messages.jsonl сеанса, когда вы его открываете)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Кредиты сеанса",
      "Context used": "Использовано контекста",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Кредиты относятся к этому сеансу; расход тарифа показан в виджете квот ИИ.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Переписка выключена. Включите её в Настройки › Общие › Сеансы Kiro › Показывать переписку на телефоне."
    }
  },
  "el": {
    "strings": {
      "s.kiro.title": "Συνεδρίες Kiro",
      "s.kiro.hint": "Εμφάνιση των πρόσφατων συνεδριών Kiro (IDE και CLI) στο widget συνεδριών AI (απενεργοποιημένο από προεπιλογή). Το Kiro τις κρατά στο ~/.kiro/sessions και ένα Kiro που εκτελείται κρατά μίσθωση σε κάθε συνεδρία που έχει ανοιχτή (~/.kiro/session-leases). Η γραμμή δείχνει τον φάκελο του χώρου εργασίας, την κατάσταση (εργάζεται, περιμένει έγκριση, αδρανής), το μοντέλο, τις πιστώσεις που χρησιμοποίησε η συνεδρία και πόσο γεμάτο είναι το πλαίσιό της· τα prompts, οι απαντήσεις και τα ορίσματα εργαλείων μένουν εκτός γραμμής. Η χρήση του πλάνου Kiro (πιστώσεις που χρησιμοποιήθηκαν από το όριο του μήνα) είναι ο πάροχος «Kiro» των widget ορίων AI και διαβάζεται από το αρχείο καταγραφής του ίδιου του IDE.",
      "s.kiro.sessions": "Εμφάνιση συνεδριών Kiro",
      "s.kiro.shareSessionTitles": "Εμφάνιση των τίτλων των συνεδριών Kiro στο τηλέφωνο (το Kiro γράφει έναν τίτλο για κάθε συνομιλία)",
      "s.kiro.shareConversation": "Εμφάνιση της συνομιλίας στο τηλέφωνο (τα πρόσφατα prompts σας, οι απαντήσεις του Kiro και τα ονόματα των τελευταίων βημάτων του, από το messages.jsonl της συνεδρίας όταν την ανοίγετε)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Πιστώσεις συνεδρίας",
      "Context used": "Χρήση πλαισίου",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Οι πιστώσεις αφορούν αυτή τη συνεδρία· η χρήση του πλάνου βρίσκεται στο widget ορίων AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Η συνομιλία είναι απενεργοποιημένη. Ενεργοποιήστε την στις Ρυθμίσεις › Γενικά › Συνεδρίες Kiro › Εμφάνιση της συνομιλίας στο τηλέφωνο."
    }
  },
  "vi": {
    "strings": {
      "s.kiro.title": "Phiên Kiro",
      "s.kiro.hint": "Hiện các phiên Kiro gần đây (IDE và CLI) trên widget phiên AI (tắt theo mặc định). Kiro lưu chúng trong ~/.kiro/sessions, và một Kiro đang chạy giữ một lease trên mỗi phiên nó đang mở (~/.kiro/session-leases). Hàng hiển thị thư mục không gian làm việc, trạng thái (đang làm việc, đang chờ phê duyệt, rảnh), mô hình, số tín dụng phiên đã dùng và mức đầy của ngữ cảnh; lời nhắc, câu trả lời và đối số công cụ không xuất hiện trên hàng. Mức dùng gói Kiro (tín dụng đã dùng trên hạn mức của tháng) là nhà cung cấp \"Kiro\" của các widget hạn mức AI, đọc từ nhật ký riêng của IDE.",
      "s.kiro.sessions": "Hiện phiên Kiro",
      "s.kiro.shareSessionTitles": "Hiện tiêu đề phiên Kiro trên điện thoại (Kiro viết một tiêu đề cho mỗi cuộc trò chuyện)",
      "s.kiro.shareConversation": "Hiện cuộc trò chuyện trên điện thoại (các lời nhắc gần đây của bạn, câu trả lời của Kiro và tên các bước cuối, đọc từ messages.jsonl của phiên khi bạn mở nó)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Tín dụng phiên",
      "Context used": "Ngữ cảnh đã dùng",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Tín dụng là của phiên này; mức dùng gói nằm trên widget hạn mức AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Cuộc trò chuyện đang tắt. Bật nó trong Thiết lập › Chung › Phiên Kiro › Hiện cuộc trò chuyện trên điện thoại."
    }
  },
  "zh": {
    "strings": {
      "s.kiro.title": "Kiro 会话",
      "s.kiro.hint": "在 AI 会话小组件中显示最近的 Kiro 会话（IDE 和 CLI，默认关闭）。Kiro 将它们保存在 ~/.kiro/sessions 下，正在运行的 Kiro 会为它打开的每个会话持有一个租约（~/.kiro/session-leases）。该行显示工作区文件夹、状态（工作中、等待批准、空闲）、模型、会话使用的积分以及上下文的占用比例；提示词、回复和工具参数不会出现在该行。Kiro 套餐的用量（本月额度中已用的积分）是 AI 配额小组件中的“Kiro”提供方，读取自 IDE 自身的日志。",
      "s.kiro.sessions": "显示 Kiro 会话",
      "s.kiro.shareSessionTitles": "在手机上显示 Kiro 会话标题（Kiro 会为每个聊天写一个标题）",
      "s.kiro.shareConversation": "在手机上显示对话（你最近的提示词、Kiro 的回复及其最近步骤的名称，在你打开会话时从该会话的 messages.jsonl 读取）"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "会话积分",
      "Context used": "已用上下文",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "积分仅针对此会话；套餐用量见 AI 配额小组件。",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "对话已关闭。请在“设置 › 通用 › Kiro 会话 › 在手机上显示对话”中打开。"
    }
  },
  "ja": {
    "strings": {
      "s.kiro.title": "Kiro のセッション",
      "s.kiro.hint": "最近の Kiro セッション（IDE と CLI）を AI セッションウィジェットに表示します（既定ではオフ）。Kiro はそれらを ~/.kiro/sessions に保存し、実行中の Kiro は開いている各セッションにリースを保持します（~/.kiro/session-leases）。行にはワークスペースのフォルダー、状態（作業中、承認待ち、待機中）、モデル、セッションが使ったクレジット、コンテキストの使用率が表示されます。プロンプト、返答、ツールの引数は行に表示されません。Kiro のプランの使用量（今月の上限のうち使ったクレジット）は AI クォータウィジェットの「Kiro」プロバイダーで、IDE 自身のログから読み取ります。",
      "s.kiro.sessions": "Kiro のセッションを表示",
      "s.kiro.shareSessionTitles": "Kiro のセッションのタイトルを電話に表示（Kiro はチャットごとにタイトルを付けます）",
      "s.kiro.shareConversation": "会話を電話に表示（最近のプロンプト、Kiro の返答、最後のステップの名前。セッションを開いたときにその messages.jsonl から読み取ります）"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "セッションのクレジット",
      "Context used": "使用中のコンテキスト",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "クレジットはこのセッションのものです。プランの使用量は AI クォータウィジェットにあります。",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "会話はオフです。設定 › 一般 › Kiro のセッション › 会話を電話に表示 で有効にします。"
    }
  },
  "ko": {
    "strings": {
      "s.kiro.title": "Kiro 세션",
      "s.kiro.hint": "최근 Kiro 세션(IDE 및 CLI)을 AI 세션 위젯에 표시합니다(기본값은 꺼짐). Kiro는 세션을 ~/.kiro/sessions에 보관하고, 실행 중인 Kiro는 열려 있는 각 세션에 임대를 유지합니다(~/.kiro/session-leases). 행에는 작업 공간 폴더, 상태(작업 중, 승인 대기 중, 유휴), 모델, 세션이 사용한 크레딧과 컨텍스트 사용률이 표시되며, 프롬프트, 답변, 도구 인수는 행에 표시되지 않습니다. Kiro 요금제 사용량(이번 달 한도 중 사용한 크레딧)은 AI 할당량 위젯의 \"Kiro\" 제공자이며 IDE 자체 로그에서 읽습니다.",
      "s.kiro.sessions": "Kiro 세션 표시",
      "s.kiro.shareSessionTitles": "휴대폰에 Kiro 세션 제목 표시(Kiro는 채팅마다 제목을 작성합니다)",
      "s.kiro.shareConversation": "휴대폰에 대화 표시(최근 프롬프트, Kiro의 답변 및 마지막 단계의 이름, 세션을 열 때 해당 세션의 messages.jsonl에서 읽음)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "세션 크레딧",
      "Context used": "사용한 컨텍스트",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "크레딧은 이 세션의 것입니다. 요금제 사용량은 AI 할당량 위젯에 있습니다.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "대화가 꺼져 있습니다. 설정 › 일반 › Kiro 세션 › 휴대폰에 대화 표시에서 켜십시오."
    }
  },
  "id": {
    "strings": {
      "s.kiro.title": "Sesi Kiro",
      "s.kiro.hint": "Tampilkan sesi Kiro terbaru (IDE dan CLI) di widget sesi AI (nonaktif secara default). Kiro menyimpannya di ~/.kiro/sessions, dan Kiro yang sedang berjalan memegang lease pada setiap sesi yang dibukanya (~/.kiro/session-leases). Baris menampilkan folder ruang kerja, status (bekerja, menunggu persetujuan, diam), model, kredit yang dipakai sesi, dan seberapa penuh konteksnya; prompt, balasan, dan argumen alat tidak masuk ke baris. Pemakaian paket Kiro (kredit terpakai dari batas bulan ini) adalah penyedia \"Kiro\" di widget kuota AI, dibaca dari log IDE itu sendiri.",
      "s.kiro.sessions": "Tampilkan sesi Kiro",
      "s.kiro.shareSessionTitles": "Tampilkan judul sesi Kiro di ponsel (Kiro menulis judul untuk setiap obrolan)",
      "s.kiro.shareConversation": "Tampilkan percakapan di ponsel (prompt terbaru Anda, balasan Kiro, dan nama langkah terakhirnya, dibaca dari messages.jsonl sesi saat Anda membukanya)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Kredit sesi",
      "Context used": "Konteks terpakai",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Kredit ini untuk sesi ini; pemakaian paket ada di widget kuota AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Percakapan dimatikan. Hidupkan di Pengaturan › Umum › Sesi Kiro › Tampilkan percakapan di ponsel."
    }
  },
  "th": {
    "strings": {
      "s.kiro.title": "เซสชัน Kiro",
      "s.kiro.hint": "แสดงเซสชัน Kiro ล่าสุด (IDE และ CLI) บนวิดเจ็ตเซสชัน AI (ปิดเป็นค่าเริ่มต้น) Kiro เก็บไว้ที่ ~/.kiro/sessions และ Kiro ที่กำลังทำงานจะถือสิทธิ์ (lease) ของแต่ละเซสชันที่เปิดอยู่ (~/.kiro/session-leases) แถวจะแสดงโฟลเดอร์พื้นที่ทำงาน สถานะ (กำลังทำงาน รอการอนุมัติ ว่าง) โมเดล เครดิตที่เซสชันใช้ และบริบทเต็มแค่ไหน ส่วนพรอมต์ คำตอบ และอาร์กิวเมนต์ของเครื่องมือจะไม่อยู่ในแถว การใช้งานแพ็กเกจ Kiro (เครดิตที่ใช้จากขีดจำกัดของเดือน) คือผู้ให้บริการ \"Kiro\" ในวิดเจ็ตโควตา AI ซึ่งอ่านจากบันทึกของ IDE เอง",
      "s.kiro.sessions": "แสดงเซสชัน Kiro",
      "s.kiro.shareSessionTitles": "แสดงชื่อเซสชัน Kiro บนโทรศัพท์ (Kiro ตั้งชื่อให้แต่ละแชต)",
      "s.kiro.shareConversation": "แสดงการสนทนาบนโทรศัพท์ (พรอมต์ล่าสุดของคุณ คำตอบของ Kiro และชื่อขั้นตอนล่าสุด อ่านจาก messages.jsonl ของเซสชันเมื่อคุณเปิด)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "เครดิตของเซสชัน",
      "Context used": "บริบทที่ใช้",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "เครดิตเป็นของเซสชันนี้ ส่วนการใช้งานแพ็กเกจอยู่ในวิดเจ็ตโควตา AI",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "การสนทนาถูกปิดอยู่ โปรดเปิดใน ตั้งค่า › ทั่วไป › เซสชัน Kiro › แสดงการสนทนาบนโทรศัพท์"
    }
  },
  "uk": {
    "strings": {
      "s.kiro.title": "Сеанси Kiro",
      "s.kiro.hint": "Показувати нещодавні сеанси Kiro (IDE і CLI) у віджеті сеансів ШІ (типово вимкнено). Kiro зберігає їх у ~/.kiro/sessions, а запущений Kiro тримає оренду на кожному відкритому сеансі (~/.kiro/session-leases). У рядку видно теку робочого простору, стан (працює, чекає схвалення, простоює), модель, кредити, витрачені сеансом, і заповненість контексту; запити, відповіді й аргументи інструментів у рядок не потрапляють. Використання тарифу Kiro (витрачені кредити з місячного ліміту) — це постачальник «Kiro» у віджетах квот ШІ, він читається з власного журналу IDE.",
      "s.kiro.sessions": "Показувати сеанси Kiro",
      "s.kiro.shareSessionTitles": "Показувати назви сеансів Kiro на телефоні (Kiro пише назву для кожного чату)",
      "s.kiro.shareConversation": "Показувати розмову на телефоні (ваші нещодавні запити, відповіді Kiro та назви його останніх кроків; читається з messages.jsonl сеансу, коли ви його відкриваєте)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Кредити сеансу",
      "Context used": "Використано контексту",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Кредити стосуються цього сеансу; використання тарифу показано у віджеті квот ШІ.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Розмову вимкнено. Увімкніть її в Параметри › Загальні › Сеанси Kiro › Показувати розмову на телефоні."
    }
  },
  "hi": {
    "strings": {
      "s.kiro.title": "Kiro सत्र",
      "s.kiro.hint": "हाल के Kiro सत्र (IDE और CLI) AI सत्र विजेट पर दिखाएँ (डिफ़ॉल्ट रूप से बंद)। Kiro उन्हें ~/.kiro/sessions में रखता है, और चल रहा Kiro अपने हर खुले सत्र पर एक लीज़ रखता है (~/.kiro/session-leases)। पंक्ति में वर्कस्पेस फ़ोल्डर, स्थिति (काम कर रहा है, मंज़ूरी का इंतज़ार, निष्क्रिय), मॉडल, सत्र द्वारा इस्तेमाल किए गए क्रेडिट और संदर्भ कितना भरा है, दिखते हैं; प्रॉम्प्ट, जवाब और टूल आर्ग्युमेंट पंक्ति पर नहीं आते। Kiro प्लान का उपयोग (महीने की सीमा में से इस्तेमाल हुए क्रेडिट) AI कोटा विजेट का \"Kiro\" प्रदाता है, जो IDE के अपने लॉग से पढ़ा जाता है।",
      "s.kiro.sessions": "Kiro सत्र दिखाएँ",
      "s.kiro.shareSessionTitles": "फ़ोन पर Kiro सत्रों के शीर्षक दिखाएँ (Kiro हर चैट के लिए एक शीर्षक लिखता है)",
      "s.kiro.shareConversation": "फ़ोन पर बातचीत दिखाएँ (आपके हाल के प्रॉम्प्ट, Kiro के जवाब और उसके आखिरी चरणों के नाम, सत्र खोलने पर उसके messages.jsonl से पढ़े जाते हैं)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "सत्र क्रेडिट",
      "Context used": "इस्तेमाल हुआ संदर्भ",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "क्रेडिट इस सत्र के हैं; प्लान का उपयोग AI कोटा विजेट पर है।",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "बातचीत बंद है। इसे सेटिंग्स › सामान्य › Kiro सत्र › फ़ोन पर बातचीत दिखाएँ में चालू करें।"
    }
  },
  "cs": {
    "strings": {
      "s.kiro.title": "Relace Kiro",
      "s.kiro.hint": "Zobrazit nedávné relace Kiro (IDE a CLI) ve widgetu relací AI (ve výchozím stavu vypnuto). Kiro je ukládá do ~/.kiro/sessions a spuštěné Kiro drží zápůjčku (lease) na každé otevřené relaci (~/.kiro/session-leases). Řádek ukazuje složku pracovního prostoru, stav (pracuje, čeká na schválení, nečinná), model, kredity spotřebované relací a zaplnění kontextu; prompty, odpovědi a argumenty nástrojů se na řádek nedostanou. Využití tarifu Kiro (spotřebované kredity z měsíčního limitu) je poskytovatel „Kiro“ ve widgetech kvót AI, čtený z vlastního protokolu IDE.",
      "s.kiro.sessions": "Zobrazit relace Kiro",
      "s.kiro.shareSessionTitles": "Zobrazit názvy relací Kiro na telefonu (Kiro píše název pro každý chat)",
      "s.kiro.shareConversation": "Zobrazit konverzaci na telefonu (vaše nedávné prompty, odpovědi Kiro a názvy jeho posledních kroků, čtené ze souboru messages.jsonl relace, když ji otevřete)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "Kredity relace",
      "Context used": "Využitý kontext",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "Kredity patří k této relaci; využití tarifu je ve widgetu kvót AI.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "Konverzace je vypnutá. Zapněte ji v Nastavení › Obecné › Relace Kiro › Zobrazit konverzaci na telefonu."
    }
  },
  "ar": {
    "strings": {
      "s.kiro.title": "جلسات Kiro",
      "s.kiro.hint": "إظهار جلسات Kiro الأخيرة (IDE وCLI) في أداة جلسات الذكاء الاصطناعي (معطّل افتراضيًا). يحفظها Kiro في ~/.kiro/sessions، ويحتفظ Kiro قيد التشغيل بعقد إيجار على كل جلسة مفتوحة لديه (~/.kiro/session-leases). يعرض الصف مجلد مساحة العمل والحالة (يعمل، ينتظر موافقة، خامل) والنموذج والأرصدة التي استخدمتها الجلسة ومدى امتلاء سياقها؛ أما المطالبات والردود ووسائط الأدوات فلا تظهر في الصف. استخدام خطة Kiro (الأرصدة المستخدمة من حد الشهر) هو المزوّد «Kiro» في أدوات حصص الذكاء الاصطناعي، ويُقرأ من سجل IDE نفسه.",
      "s.kiro.sessions": "إظهار جلسات Kiro",
      "s.kiro.shareSessionTitles": "إظهار عناوين جلسات Kiro على الهاتف (يكتب Kiro عنوانًا لكل محادثة)",
      "s.kiro.shareConversation": "إظهار المحادثة على الهاتف (مطالباتك الأخيرة وردود Kiro وأسماء خطواته الأخيرة، تُقرأ من ملف messages.jsonl للجلسة عند فتحها)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "أرصدة الجلسة",
      "Context used": "السياق المستخدم",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "الأرصدة لهذه الجلسة؛ استخدام الخطة موجود في أداة حصص الذكاء الاصطناعي.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "المحادثة مغلقة. قم بتفعيلها في الإعدادات › عام › جلسات Kiro › إظهار المحادثة على الهاتف."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.kiro.title": "Kiro 工作階段",
      "s.kiro.hint": "在 AI 工作階段小工具上顯示最近的 Kiro 工作階段（IDE 與 CLI，預設關閉）。Kiro 將它們存放在 ~/.kiro/sessions 下，執行中的 Kiro 會為每個開啟的工作階段持有租約（~/.kiro/session-leases）。該列會顯示工作區資料夾、狀態（工作中、等待核准、閒置）、模型、工作階段使用的點數，以及內容脈絡的佔用比例；提示、回覆與工具參數不會出現在該列。Kiro 方案的用量（本月上限中已用的點數）是 AI 配額小工具中的「Kiro」提供者，讀取自 IDE 本身的記錄檔。",
      "s.kiro.sessions": "顯示 Kiro 工作階段",
      "s.kiro.shareSessionTitles": "在手機上顯示 Kiro 工作階段標題（Kiro 會為每段對話寫一個標題）",
      "s.kiro.shareConversation": "在手機上顯示對話（你最近的提示、Kiro 的回覆及其最近步驟的名稱，於開啟工作階段時從其 messages.jsonl 讀取）"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "工作階段點數",
      "Context used": "已用內容脈絡",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "點數僅屬於此工作階段；方案用量請見 AI 配額小工具。",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "對話功能已關閉。請到「設定 › 一般 › Kiro 工作階段 › 在手機上顯示對話」開啟。"
    }
  },
  "fa": {
    "strings": {
      "s.kiro.title": "جلسه‌های Kiro",
      "s.kiro.hint": "نمایش جلسه‌های اخیر Kiro (IDE و CLI) در ابزارک جلسه‌های هوش مصنوعی (به‌طور پیش‌فرض خاموش). Kiro آن‌ها را در ~/.kiro/sessions نگه می‌دارد و هر Kiro در حال اجرا روی هر جلسه‌ای که باز کرده یک اجاره نگه می‌دارد (~/.kiro/session-leases). ردیف، پوشهٔ فضای کار، وضعیت (در حال کار، در انتظار تأیید، بیکار)، مدل، اعتبارهای مصرف‌شدهٔ جلسه و میزان پر بودن زمینه را نشان می‌دهد؛ درخواست‌ها، پاسخ‌ها و آرگومان‌های ابزار روی ردیف نمی‌آیند. مصرف طرح Kiro (اعتبارهای مصرف‌شده از سقف ماه) همان ارائه‌دهندهٔ «Kiro» در ابزارک‌های سهمیهٔ هوش مصنوعی است و از گزارش خود IDE خوانده می‌شود.",
      "s.kiro.sessions": "نمایش جلسه‌های Kiro",
      "s.kiro.shareSessionTitles": "نمایش عنوان جلسه‌های Kiro روی گوشی (Kiro برای هر گفتگو عنوانی می‌نویسد)",
      "s.kiro.shareConversation": "نمایش گفتگو روی گوشی (درخواست‌های اخیر شما، پاسخ‌های Kiro و نام آخرین گام‌هایش، که هنگام باز کردن جلسه از messages.jsonl آن خوانده می‌شوند)"
    },
    "catalog": {
      "Kiro": "Kiro"
    },
    "panel": {
      "Session credits": "اعتبارهای جلسه",
      "Context used": "زمینهٔ مصرف‌شده",
      "Credits are for this session; the plan's usage is on the AI quotas widget.": "اعتبارها مربوط به همین جلسه است؛ مصرف طرح در ابزارک سهمیهٔ هوش مصنوعی است.",
      "The conversation is off. Turn it on in Settings › General › Kiro sessions › Show the conversation on the phone.": "گفتگو خاموش است. آن را در تنظیمات › عمومی › جلسه‌های Kiro › نمایش گفتگو روی گوشی روشن کنید."
    }
  }
}));
