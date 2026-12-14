# Disclaimer sull'uso di IA

## Hai usato un'IA?
Sì.

## Perché?
Lavoro a questo progetto da solo. Quando, nel lontano 2008, scrissi la versione originale della Holonet usata dal GRV "SWLive", ero un *giovine* virgulto ancora poco più che ventenne, avevo appena iniziato la mia carriera di programmatore ed ero ancora fisicamente capace di passare notti insonni nelle settimane che precedevano ogni evento per sputare fuori feature su feature e bugfix su bugfix.

Negli anni successivi, man mano che la mia carriera avanzava, cresceva anche la consapevolezza di quanto quel progetto originale (in ASP.NET Web Forms e WPF, senza alcun unit test né processo di manutenzione) avesse bisogno quantomeno di essere riscritto. E riscritto seguendo principi di programmazione che non fossero semplicemente "quello che posso fare sacrificando 16 ore di sonno e bevendo sei caffè".

Ho provato più volte a riscrivere la Holonet da capo: prima come applicazione web con frontend in Angular, poi sostituendo il database SQLite con RavenDB, poi introducendo l'event sourcing, passando di volta in volta da una versione di .NET all'altra. Più ci lavoravo, più cercavo anche di disaccoppiare il software dal regolamento specifico di SWLive: volevo che diventasse un software generico, utilizzabile da qualsiasi GRV di ambientazione sci-fi senza doversi adeguare al regolamento del mio vecchio club. Purtroppo, tra un trasferimento all'estero, un matrimonio, due figlie e vari eventi da "vita adulta", non ho mai avuto il tempo di finire nessuna di quelle versioni.

Poi è arrivata l'IA. È stato come trovare un aiutante che, per quanto a volte imperfetto, mi fa risparmiare un sacco di tempo e lavoro, e mi aiuta a mantenere un ritmo costante.

## Quanto del codice è generato da IA e quanto è scritto a mano?

Difficile quantificarlo con precisione, visto anche che è un progetto in corso, ma certamente è più il codice generato da IA (GitHub Copilot, Kiro, Junie e Claude Code) che quello scritto da me.

Nella primissima fase, quella che ha gettato le fondamenta del progetto, gran parte del codice l'ho scritto io, a mano. Le ragioni erano varie, tra cui il voler dare agli agenti IA una base di esempio da leggere, studiare e imitare nello sviluppo futuro. Col tempo, il codice generato è aumentato e quello scritto a mano è diminuito. Tuttora divido il lavoro tra me e gli agenti IA (soprattutto Claude): le cose che trovo meno interessanti le lascio all'IA; altre volte lavoro in pair programming con lei; spesso, invece, le fornisco le specifiche di un lavoro e la lascio lavorare da sola, finché non mi richiama per prendere decisioni o valutare il risultato.

## Quali altri usi hai fatto dell'IA?

L'ho usata per:
- esplorare prototipi di alcune feature, come la simulazione di hacking;
- calcolare le probabilità di successo e fallimento di vari metodi di tiro casuale;
- esplorare rapidamente stili visivi diversi, per scegliere il più adatto al frontend;
- organizzare la documentazione di librerie, framework, pattern e componenti in fonti ottimizzate per la ricerca da parte di un LLM;
- valutare le specifiche di ogni feature e formattarle in modo che gli agenti IA le capiscano e gestiscano al meglio;
- generare i file di "steering" per KiroCrew (lo strumento principale che uso per gestire gli agenti IA);
- scrivere la documentazione della wiki del progetto (perché a nessun programmatore piace scrivere documentazione);
- fare code review del codice generato, perché quando rileggo il mio codice i problemi non li vedo mai;
- tradurre termini e testi da italiano a inglese e viceversa, perché le due lingue le so ma è un lavoro noioso;
- implementare i suggerimenti delle code review, perché a volte, ecco, cheppalle.

Significa che hanno fatto tutto Claude, Copilot & co? No: le scelte di architettura, il design delle features, le specifiche, il coordinamento del lavoro, la valutazione finale, sono miei. Leggo, e mi impegno a capire, ogni singola riga di codice, sia scritta da me sia generata dall'IA: per cui la responsabilità di ogni scelta è, alla fine dei conti, mia.
