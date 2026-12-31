"""What the sample data says, in the language of the wiki pages it is recorded for."""

TEXTS = {
    "en": {
        "manifest": (
            "Cargo manifest",
            "The crates are in **bay 4**.\n\n- 12 power cells\n- 3 focusing coils\n\nCan you collect them tonight?",
        ),
        "dock": ("Landing slot confirmed", "Dock 7 is yours until midnight."),
        "debt": ("About the debt", "We should talk. Come alone."),
        "reply": "I will be there at nine.",
        "strike": (
            "Dock strike ends",
            "Workers return to the **orbital docks** after three days.\n\n"
            "The first shuttles leave tonight. Expect long queues at the gates.",
        ),
        "storm": ("Ion storm warning", "Pilots should stay docked until morning."),
        "convoy": (
            "Convoy leaves at dawn",
            "The medicine convoy leaves **dock 3** at dawn.\n\nThe patrol escorts it as far as the old beacon.",
        ),
        "beacon": ("Old beacon repaired", "The beacon at the edge of the ring works again."),
        "false_convoy": ("Convoy cancelled", "The convoy stays at the dock. **Patrols can go home.**"),
        "false_leak": ("Reactor leak", "Station Safety", "The reactor is leaking. **Leave the ring now.**"),
        "planted": ("Harbour closed", "Harbour Authority", "The harbour is closed until noon. **Stay in your quarters.**"),
        "logs": "Mission logs",
        "day_one": ("Day one", "We reached the **orbital dock** at dawn."),
        "supplies": ("Supply list", "Rope, fuel, water."),
        "harbour": ("Harbour master", "Ask for Ilo at dock 7."),
        "accounts": "Private accounts",
        "payoffs": (
            "Payoffs",
            "The harbour master takes **200 credits** for each crate.\n\n"
            "- Paid: Monday, Thursday\n- Next: **tomorrow at dawn**\n\nHe asks no questions.",
        ),
        "route": ("The usual route", "Same price as last time. The map is attached."),
        "route_map": ("Route map", "Past the old beacon, then **north** along the ring."),
        "agreed": ("Agreed", "Leave the crates at the lock."),
        "warning": (
            "Burn this letter",
            "The patrol knows about **the third crate**.\n\n"
            "- Move it tonight\n- Tell nobody at the dock\n\nI was never here.",
        ),
        "new_file": ("Secret passage", "Behind the third locker."),
        "contact": ("Vex the smuggler", "Knows every dock."),
        "device": "Cantina terminal",
        "breached_device": "Dock {0}",
        "datapad": "Overseer's Datapad",
        "security": "Security",
        "station_map": (
            "Station map",
            "The hidden vault is **behind the reactor**.\n\n"
            "1. Take the service lift\n2. Follow the red pipes\n3. Knock twice",
        ),
        "roster": ("Shift roster", "Day shift: Kira, Vex."),
        "protected_datapad": "Smuggler's Datapad",
        "deals": "Deals",
        "ambush": (
            "The ambush",
            "They wait for the convoy **behind the third moon**.\n\nWarn the captain before midnight. Trust nobody else.",
        ),
        "prices": ("Price list", "Fuel 12, medicine 30."),
        "open_drive": "Courier's Datapad",
        "shipments": "Shipments",
        "cargo": ("Hidden cargo", "Two crates under the floor of **hold 4**."),
        "crew": ("Crew list", "Jade, Tomas, Odo."),
        "empty_drive": "Sable's Datapad",
        "second_drive": "Mako's Datapad",
        "pistol": ("Plasma Pistol", "A compact sidearm.", "Deals 2 damage per shot."),
        "coil": "Focusing Coil",
        "cell": "Power Cell",
        "salt": "Cobalt Salt",
        "moss": "Glow Moss",
        "root": "Ember Root",
        "serum": (
            "Void Fever Serum",
            "A clear amber liquid in a small vial.",
            "Cures Void Fever after ten minutes.",
        ),
        "dust": (
            "Night Dust",
            "A fine grey powder in a glass vial.",
            "The target sleeps for five minutes.",
        ),
        "fever": (
            "Void Fever",
            "A slow fever caught in deep space. The skin turns cold and pale.",
        ),
        "types": ("Component", "Weapon", "Mineral", "Antidote", "Nerve agent"),
        "rarities": ("Common", "Rare"),
    },
    "it": {
        "manifest": (
            "Lista del carico",
            "Le casse sono nella **stiva 4**.\n\n- 12 celle di energia\n- 3 bobine di focalizzazione\n\n"
            "Puoi ritirarle stasera?",
        ),
        "dock": ("Attracco confermato", "Il molo 7 è tuo fino a mezzanotte."),
        "debt": ("A proposito del debito", "Dobbiamo parlare, a quattr'occhi."),
        "reply": "Ci vediamo alle nove.",
        "strike": (
            "Finisce lo sciopero dei moli",
            "I lavoratori tornano ai **moli orbitali** dopo tre giorni.\n\n"
            "Le prime navette partono stasera. Ci saranno lunghe code ai cancelli.",
        ),
        "storm": ("Allerta tempesta ionica", "I piloti restino attraccati fino al mattino."),
        "convoy": (
            "Il convoglio parte all'alba",
            "Il convoglio dei medicinali lascia il **molo 3** all'alba.\n\n"
            "La pattuglia lo scorta fino al vecchio faro.",
        ),
        "beacon": ("Riparato il vecchio faro", "Il faro ai margini dell'anello funziona di nuovo."),
        "false_convoy": ("Convoglio annullato", "Il convoglio resta al molo. **Le pattuglie possono rientrare.**"),
        "false_leak": ("Perdita al reattore", "Sicurezza della stazione", "Il reattore perde. **Lasciate subito l'anello.**"),
        "planted": ("Porto chiuso", "Autorità portuale", "Il porto è chiuso fino a mezzogiorno. **Restate nei vostri alloggi.**"),
        "logs": "Diari di missione",
        "day_one": ("Primo giorno", "Abbiamo raggiunto il **molo orbitale** all'alba."),
        "supplies": ("Lista delle provviste", "Corda, carburante, acqua."),
        "harbour": ("Capitano del porto", "Chiedi di Ilo al molo 7."),
        "accounts": "Conti privati",
        "payoffs": (
            "Tangenti",
            "Il capitano del porto prende **200 crediti** per ogni cassa.\n\n"
            "- Pagato: lunedì, giovedì\n- Prossimo: **domani all'alba**\n\nNon fa domande.",
        ),
        "route": ("La solita rotta", "Stesso prezzo dell'altra volta. La mappa è in allegato."),
        "route_map": ("Mappa della rotta", "Oltre il vecchio faro, poi a **nord** lungo l'anello."),
        "agreed": ("D'accordo", "Lascia le casse davanti al portello."),
        "warning": (
            "Brucia questa lettera",
            "La pattuglia sa della **terza cassa**.\n\n"
            "- Spostala stanotte\n- Non dirlo a nessuno al molo\n\nIo non sono mai stato qui.",
        ),
        "new_file": ("Passaggio segreto", "Dietro il terzo armadietto."),
        "contact": ("Vex il contrabbandiere", "Conosce ogni molo."),
        "device": "Terminale della cantina",
        "breached_device": "Molo {0}",
        "datapad": "Datapad del sovrintendente",
        "security": "Sicurezza",
        "station_map": (
            "Mappa della stazione",
            "La camera segreta è **dietro il reattore**.\n\n"
            "1. Prendi il montacarichi\n2. Segui i tubi rossi\n3. Bussa due volte",
        ),
        "roster": ("Turni", "Turno di giorno: Kira, Vex."),
        "protected_datapad": "Datapad del contrabbandiere",
        "deals": "Affari",
        "ambush": (
            "L'imboscata",
            "Aspettano il convoglio **dietro la terza luna**.\n\n"
            "Avvisa il capitano prima di mezzanotte. Non fidarti di nessun altro.",
        ),
        "prices": ("Listino prezzi", "Carburante 12, medicine 30."),
        "open_drive": "Datapad del corriere",
        "shipments": "Spedizioni",
        "cargo": ("Carico nascosto", "Due casse sotto il pavimento della **stiva 4**."),
        "crew": ("Lista dell'equipaggio", "Jade, Tomas, Odo."),
        "empty_drive": "Datapad di Sable",
        "second_drive": "Datapad di Mako",
        "pistol": ("Pistola al plasma", "Un'arma compatta da fianco.", "Infligge 2 danni per colpo."),
        "coil": "Bobina di focalizzazione",
        "cell": "Cella di energia",
        "salt": "Sale di cobalto",
        "moss": "Muschio luminoso",
        "root": "Radice di brace",
        "serum": (
            "Siero della febbre del vuoto",
            "Un liquido ambrato in una piccola fiala.",
            "Cura la febbre del vuoto dopo dieci minuti.",
        ),
        "dust": (
            "Polvere notturna",
            "Una fine polvere grigia in una fiala di vetro.",
            "Il bersaglio dorme per cinque minuti.",
        ),
        "fever": (
            "Febbre del vuoto",
            "Una febbre lenta presa nello spazio profondo. La pelle diventa fredda e pallida.",
        ),
        "types": ("Componente", "Arma", "Minerale", "Antidoto", "Agente nervino"),
        "rarities": ("Comune", "Raro"),
    },
}
