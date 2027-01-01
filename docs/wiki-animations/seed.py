# /// script
# requires-python = ">=3.12"
# dependencies = ["pillow", "pymupdf", "segno"]
# ///
"""Fills an empty database with the sample data that record.py plays with. See README.md."""

import argparse
import base64
import datetime
import json
import os
import pathlib
import re
import time
import urllib.error
import urllib.request
import uuid

import pymupdf

import pictures
from sample_texts import TEXTS

ACCESS_CODE = r"\b[2-9A-Z]{4}-[2-9A-Z]{4}-[2-9A-Z]{4}\b"
WORK_SECONDS = 5


def new_id():
    return str(uuid.uuid4())


def self_id(entity):
    href = entity.get("href") or next(link["href"] for link in entity["links"] if "self" in link["rel"])
    return href.rstrip("/").split("/")[-1]


class Api:
    """The backend's API, as the administrator or, with `cookie`, as a device."""

    def __init__(self, address, password):
        self.address = f"{address}/api/v1"
        self.token = None
        headers, _ = self.send("POST", "/admin/session", {"userName": "admin", "password": password})
        self.token = headers["Authorization"]

    def send(self, method, path, body=None, cookie=None):
        data = None if body is None else json.dumps(body).encode()
        request = urllib.request.Request(self.address + path, method=method, data=data)
        request.add_header("Accept", "application/vnd.siren+json, application/json, application/pdf")
        request.add_header("Content-Type", "application/json")
        if cookie is not None:
            request.add_header("Cookie", cookie)
        elif self.token is not None:
            request.add_header("Authorization", self.token)
        try:
            with urllib.request.urlopen(request) as answer:
                return answer.headers, answer.read()
        except urllib.error.HTTPError as error:
            raise SystemExit(f"{method} {path}: {error.code} {error.read().decode()[:500]}") from error

    def call(self, method, path, body=None, cookie=None):
        content = self.send(method, path, body, cookie)[1]
        return json.loads(content) if content else None

    def make(self, path, **body):
        return self_id(self.call("POST", path, body))

    def version(self, path):
        return self.call("GET", path)["properties"]["version"]


class Seed:
    def __init__(self, api, texts):
        self.api = api
        self.texts = texts
        self.networks = []
        self.characters = {}

    def run(self):
        self.add_networks()
        self.add_skills()
        self.add_characters()
        access_codes = self.print_access_cards()
        self.add_conditions()
        self.add_messages()
        self.add_news()
        self.teach_flagging("Nia Sol")
        self.teach_hacking("Odo Rell", "Sable Rin", "Mako Dray", "Lio Venn", "Rook Ansel", "Zara Quill", "Ivo Strand")
        self.teach_remote_hacking("Cass Orlan")
        self.teach_planting("Zara Quill", "Ivo Strand")
        cards = self.add_items() | self.add_substances() | self.add_datapads()
        cards["blood"] = [self.character("Tomas Ferro")["qrIdentifier"]]
        self.add_personal_files(access_codes["Kira Nox"])
        self.shorten_minigames()
        self.add_protected_files(access_codes["Nia Sol"])
        self.add_secret_messages(access_codes["Nia Sol"], access_codes["Bram Oke"])
        self.add_file(self.signed_in(access_codes["Teo Varr"], self.networks[1]), "supplies")
        self.set_wait(0)
        self.make_products(access_codes["Odo Rell"], cards)
        self.set_wait(WORK_SECONDS)
        return {"networks": self.networks, "accessCodes": access_codes, "cards": cards}

    def add_networks(self):
        for code, name, theme in (
            ("core-planets", "Core Planets Network", "blue"),
            ("free-traders", "Free Traders Exchange", "green"),
            ("frontier", "Frontier Relay", "amber"),
        ):
            network = self.api.make(
                "/networks", code=code, name=name, description=None, theme=theme, protectionLevel=1
            )
            self.networks.append(network)
        path = f"/networks/{self.networks[0]}"
        self.api.call("POST", f"{path}/make-default", {"version": self.api.version(path)})

    def add_skills(self):
        self.talent = self.api.make(
            "/talents", name="Specialist", description=None, speciesIds=[], characterTypeIds=[], prerequisiteGroups=[]
        )
        flags = {
            "Field Surgery": "givesMedicalAnalysis",
            "Substance Lore": "givesChemicalIdentification",
            "Medical Chemistry": "accessMedicalChemistryLab",
            "Biochemistry": "accessBiochemistryLab",
            "Technical Assembly": "accessTechnicalWorkbench",
            "Cybersecurity": "accessCybersecurity",
            "Advanced Cybersecurity": "improvesCybersecurity",
        }
        self.skills = [self.add_skill(name, flag) for name, flag in flags.items()]

    def add_skill(self, name, flag):
        return self.api.make(
            "/skills",
            name=name,
            description=None,
            cost=1,
            isMultiPurchase=False,
            isAdvanced=False,
            talentIds=[self.talent],
            gameFlags=[flag],
            cardFlagIds=[],
            newCardFlagNames=[],
            prerequisiteGroups=[],
        )

    def add_characters(self):
        core_planets, free_traders, frontier = self.networks
        self.add_character("Rook Ansel", core_planets)
        self.add_character("Zara Quill", core_planets)
        self.add_character("Ivo Strand", core_planets)
        self.add_character("Cass Orlan", core_planets)
        guests = ("Kira Nox", "Vex Tarn", "Jade Moro", "Tomas Ferro", "Odo Rell", "Sable Rin", "Mako Dray", "Lio Venn")
        for name in guests:
            self.add_character(name, core_planets, networkIds=[free_traders])
            self.buy_every_skill(self.characters[name])
        # Only for a hacker to find: nobody meets them on the default network.
        stranger = {"kind": "npc", "hasDefaultNetwork": False, "networkIds": [frontier]}
        self.add_character("Nia Sol", frontier, protection_level=1, **stranger)
        # So that they can encrypt their own files.
        self.buy_every_skill(self.characters["Nia Sol"])
        self.add_character("Bram Oke", frontier, **stranger)
        trader = {"kind": "npc", "hasDefaultNetwork": False, "networkIds": [free_traders]}
        self.add_character("Teo Varr", free_traders, **trader)

    def add_character(self, name, inbox_network, protection_level=0, **details):
        player = self.api.make(
            "/players", displayName=f"Player of {name}", email=None, phone=None, notes=None, type="player"
        )
        inbox = {
            "networkId": inbox_network,
            "isOpen": True,
            "name": name.lower().replace(" ", "-"),
            "protectionLevel": protection_level,
        }
        self.characters[name] = self.api.make(
            f"/players/{player}/characters",
            **{
                "name": name,
                "title": None,
                "species": None,
                "gender": None,
                "characterType": None,
                "experiencePoints": 20,
                "kind": "pc",
                "hasDefaultNetwork": True,
                "statValues": [],
                "newStats": [],
                "inboxes": [inbox],
                **details,
            },
        )

    def buy_every_skill(self, character):
        path = f"/characters/{character}/skills"
        bought = [{"skillId": skill, "talentId": self.talent, "count": 1, "specifics": None} for skill in self.skills]
        change = {"version": self.api.version(path), "talentIds": [self.talent], "skills": bought}
        self.api.call("PUT", path, change)

    def teach_flagging(self, name):
        """This character's cybersecurity level is then as high as the hacking level of those who plant stories."""
        self.skills.append(self.add_skill("Master Cybersecurity", "improvesCybersecurity"))
        self.buy_every_skill(self.characters[name])

    def teach_hacking(self, *names):
        """Only these characters hack, so that the Computer of the others shows only encryption."""
        self.skills.append(self.add_skill("Hacking", "accessHacking"))
        for name in names:
            self.buy_every_skill(self.characters[name])

    def teach_remote_hacking(self, name):
        """Only this character's Computer offers it. Every device has all the networks, so each one is a bridge."""
        remote_hacking = self.add_skill("Remote Hacking", "givesRemoteHacking")
        self.skills.append(remote_hacking)
        self.buy_every_skill(self.characters[name])
        self.skills.remove(remote_hacking)

    def teach_planting(self, *names):
        """Only these characters reach the minimum level, so that the news offers the others no planting."""
        self.skills += [self.add_skill(skill, "improvesHacking") for skill in ("Advanced Hacking", "Master Hacking")]
        for name in names:
            self.buy_every_skill(self.characters[name])

    def character(self, name):
        return self.api.call("GET", f"/characters/{self.characters[name]}")["properties"]

    def print_access_cards(self):
        event = self.api.make("/events", name="Outpost Zero", description=None, baseExperience=None)
        day = {"date": str(datetime.date.today()), "experience": 2}
        days = self.api.call("POST", f"/events/{event}/days", day)["properties"]["days"]
        codes = {}
        for name, character in self.characters.items():
            participant = {"characterId": character, "dayIds": [each["dayId"] for each in days]}
            self.api.call("POST", f"/events/{event}/participants", participant)
            _, pdf = self.api.send("POST", f"/events/{event}/access-cards", {"characterIds": [character]})
            text = "\n".join(page.get_text() for page in pymupdf.open(stream=pdf, filetype="pdf"))
            codes[name] = re.findall(ACCESS_CODE, text)[-1]
        return codes

    def add_conditions(self):
        name, description = self.texts["fever"]
        condition = self.api.make("/conditions", name=name, description=description, sampleCodes=["XK42"])
        path = f"/characters/{self.characters['Tomas Ferro']}"
        self.api.call("POST", f"{path}/conditions", {"version": self.api.version(path), "conditionId": condition})

    def add_messages(self):
        def inbox_of(name):
            return self.character(name)["inboxes"][0]["inboxId"]

        for sender, key in (("Odo Rell", "debt"), ("Jade Moro", "dock"), ("Vex Tarn", "manifest")):
            title, body = self.texts[key]
            message = {
                "messageId": new_id(),
                "senderInboxId": inbox_of(sender),
                "recipientInboxIds": [inbox_of("Kira Nox")],
                "title": title,
                "body": body,
                "replyToMessageId": None,
            }
            self.api.call("POST", "/messages", message)

    def add_news(self):
        now = datetime.datetime.now(datetime.UTC)
        core_planets, _, frontier = self.networks
        for network, author, key, hours_ago in (
            (core_planets, "Jade Moro", "storm", 5),
            (core_planets, "Jade Moro", "strike", 1),
            (frontier, "Bram Oke", "beacon", 5),
            (frontier, "Bram Oke", "convoy", 1),
        ):
            title, body = self.texts[key]
            story = {
                "storyId": new_id(),
                "networkId": network,
                "authorId": self.characters[author],
                "title": title,
                "body": body,
                "hackingDifficulty": 1,
                "startsAt": (now - datetime.timedelta(hours=hours_ago)).isoformat(),
                "endsAt": (now + datetime.timedelta(days=30)).isoformat(),
            }
            self.api.call("POST", "/news", story)

    def add_items(self):
        component, weapon, *_ = self.texts["types"]
        component_type, weapon_type = (self.api.make("/item-types", name=name) for name in (component, weapon))
        self.common, self.rare = (self.api.make("/rarities", name=name) for name in self.texts["rarities"])

        def item(texts, item_type, rarity, charges=None, parts=()):
            name, description, effect = texts
            return self.api.make(
                "/items",
                name=name,
                itemTypeId=item_type,
                rarityId=rarity,
                description=description,
                effect=effect,
                cost=20,
                charges=charges,
                expiresOn=None,
                recipeLevel=0,
                makesEmptyDatapad=False,
                components=[{"itemId": part, "quantity": 1} for part in parts],
                clonedFromItemId=None,
            )

        coil, cell = (item((self.texts[key], None, None), component_type, self.common) for key in ("coil", "cell"))
        pistol = item(self.texts["pistol"], weapon_type, self.rare, 6, (coil, cell))
        self.add_picture(f"/items/{pistol}", pictures.pistol())
        printed = {"coil": coil, "cell": cell, "pistol": pistol}
        return {key: self.print_cards("item", entity) for key, entity in printed.items()}

    def add_substances(self):
        _, _, mineral, antidote, nerve_agent = self.texts["types"]
        types = {
            role: self.api.make("/substance-types", name=name, role=role)
            for name, role in ((mineral, "ingredient"), (antidote, "medicine"), (nerve_agent, "toxin"))
        }

        def substance(texts, role, rarity, use="inert", efficacy=0, recipe=()):
            name, description, effect = texts
            return self.api.make(
                "/substances",
                name=name,
                substanceTypeId=types[role],
                rarityId=rarity,
                description=description,
                effect=effect,
                cost=5,
                expiresOn=None,
                recipeLevel=0,
                useMode=use,
                efficacy=efficacy,
                ingredients=[{"substanceId": part, "quantity": 1} for part in recipe],
                clonedFromSubstanceId=None,
            )

        salt, moss, root = (
            substance((self.texts[key], None, None), "ingredient", self.common) for key in ("salt", "moss", "root")
        )
        serum = substance(self.texts["serum"], "medicine", self.rare, "injection", 3, (salt, moss))
        dust = substance(self.texts["dust"], "toxin", self.rare, "inhalation", 2, (salt, root))
        self.add_picture(f"/substances/{serum}", pictures.vial("#c9a23a", "#e0c063"))
        self.add_picture(f"/substances/{dust}", pictures.vial("#7d7a8c", "#9a97a8"))
        printed = {"salt": salt, "moss": moss, "root": root, "serum": serum}
        return {key: self.print_cards("substance", entity) for key, entity in printed.items()}

    def add_datapads(self):
        return {
            "datapad": self.add_datapad("datapad", "security", ("station_map", "roster")),
            "protected_datapad": self.add_datapad("protected_datapad", "deals", ("ambush", "prices"), difficulty=1),
            "open_drive": self.add_datapad("open_drive", "shipments", ("cargo", "crew"), is_read_write=True),
            "empty_drive": self.print_cards("datapad", self.add_empty_datapad("empty_drive", is_read_write=True)),
            "second_drive": self.print_cards("datapad", self.add_empty_datapad("second_drive", is_read_write=True)),
        }

    def add_datapad(self, name, folder_name, files, difficulty=0, is_read_write=False):
        """A datapad with the first file in its folder and the second beside it."""
        datapad, folder = self.add_empty_datapad(name, difficulty, is_read_write), new_id()
        details = {"parentFolderId": None, "name": self.texts[folder_name], "encryptionLevel": 0}
        self.api.call("POST", f"/datapads/{datapad}/folders", {"folderId": folder, **details})
        for key, parent in zip(files, (folder, None), strict=True):
            title, body = self.texts[key]
            details = {"parentFolderId": parent, "title": title, "body": body, "encryptionLevel": 0}
            self.api.call("POST", f"/datapads/{datapad}/files", {"fileId": new_id(), **details})
        return self.print_cards("datapad", datapad)

    def add_empty_datapad(self, name, difficulty=0, is_read_write=False):
        datapad = new_id()
        details = {
            "name": self.texts[name],
            "description": None,
            "accessCode": None,
            "hackingDifficulty": difficulty,
            "isReadWrite": is_read_write,
        }
        self.api.call("POST", "/datapads", {"datapadId": datapad, **details})
        return datapad

    def add_picture(self, path, content):
        picture = {"version": self.api.version(path), "content": base64.b64encode(content).decode()}
        self.api.call("PUT", f"{path}/image", picture)

    def print_cards(self, kind, entity):
        """Prints cards and returns the text of their QR codes."""
        order = {"printId": new_id(), f"{kind}Ids": [entity], f"copiesPer{kind.capitalize()}": 8}
        self.api.send("POST", f"/{kind}-cards/print", order)
        copies = self.api.call("GET", f"/{kind}s/{entity}/copies")["entities"]
        return [copy["properties"]["qrCode"] for copy in copies]

    def signed_in(self, access_code, network=None):
        """The cookies of a new device on which the character is signed in, on the default network if none is given."""
        issued = self.api.call("POST", "/devices/registration-codes", {"networkIds": self.networks})
        registration = {"code": issued["properties"]["code"], "name": f"Seed {new_id()}"}
        headers, _ = self.api.send("POST", "/device/registration", registration, cookie="")
        device = headers["Set-Cookie"].split(";")[0]
        path = f"/device/networks/{network or self.networks[0]}/sign-in"
        headers, _ = self.api.send("POST", path, {"accessCode": access_code}, device)
        return "; ".join([device, *(cookie.split(";")[0] for cookie in headers.get_all("Set-Cookie"))])

    def add_personal_files(self, access_code):
        session = self.signed_in(access_code)
        logs = self.add_folder(session, "logs")
        for key, parent in (("day_one", logs), ("harbour", None), ("supplies", None)):
            self.add_file(session, key, parent)

    def add_protected_files(self, access_code):
        """The Storage of a stranger, open to a hacker but for one encrypted folder."""
        session = self.signed_in(access_code, self.networks[2])
        accounts = self.add_folder(session, "accounts")
        self.add_file(session, "payoffs", accounts)
        self.add_file(session, "supplies")
        self.encrypt_folder(session, accounts)

    def add_secret_messages(self, owner_code, friend_code):
        """The inbox of the same stranger, with a message that its owner hid."""
        owner, friend = (self.signed_in(code, self.networks[2]) for code in (owner_code, friend_code))
        self.send_message(friend, "#nia-sol@frontier", "route", [self.add_file(friend, "route_map")])
        self.send_message(owner, "#bram-oke@frontier", "agreed")
        hidden = self.send_message(friend, "#nia-sol@frontier", "warning")
        self.api.call("POST", f"/device/mailbox/inbox/{hidden}/hidden", {"requestId": new_id()}, owner)

    def send_message(self, session, address, key, attached_files=()):
        title, body = self.texts[key]
        message = {
            "requestId": new_id(),
            "addresses": [address],
            "title": title,
            "body": body,
            "attachmentFileIds": list(attached_files),
        }
        return self.api.call("POST", "/device/mailbox/sent", message, session)["properties"]["messageId"]

    def add_folder(self, session, key):
        folder = {"requestId": new_id(), "name": self.texts[key]}
        return self.api.call("POST", "/device/storage/folders", folder, session)["properties"]["itemId"]

    def encrypt_folder(self, session, folder, level=1):
        """The owner asks for the encryption, plays it as their own helper, and confirms it."""
        path = f"/device/storage/folders/{folder}"
        asked = self.api.call("POST", f"{path}/encryption-requests", {}, session)["properties"]
        request = asked["encryptionRequestId"]
        computer = "/device/computer/encryption-requests"
        opened = self.api.call("POST", computer, {"code": asked["code"]}, session)["properties"]
        time.sleep(next(choice["seconds"] for choice in opened["choices"] if choice["level"] == level) + 1)
        self.api.call("POST", f"{computer}/{request}/approval", {"requestId": new_id(), "level": level}, session)
        approved = self.api.call("GET", f"/device/encryption-requests/{request}", cookie=session)["properties"]
        compared = approved["comparison"]
        confirmation = {
            "requestId": new_id(),
            "encryptionRequestId": request,
            "version": compared["itemVersion"],
            "levelBefore": compared["levelBefore"],
            "levelAfter": compared["levelAfter"],
        }
        self.api.call("POST", f"{path}/encryption", confirmation, session)

    def add_file(self, session, key, parent=None):
        title, body = self.texts[key]
        file = {"requestId": new_id(), "parentFolderId": parent, "title": title, "body": body}
        return self.api.call("POST", "/device/storage/files", file, session)["properties"]["itemId"]

    def set_wait(self, seconds):
        path = "/game-settings/wait-times"
        names = (
            "medicalAnalysis",
            "medicalChemistryLab",
            "biochemistryLab",
            "technicalWorkbench",
            "itemIdentification",
            "substanceIdentification",
        )
        waits = {f"{name}Seconds": seconds for name in names}
        self.api.call("PUT", path, {"version": self.api.version(path), **waits})

    def shorten_minigames(self):
        path = "/game-settings/hacking"
        saved = self.api.call("GET", path)["properties"]
        change = {
            **saved["values"],
            "encryptionSecondsPerLevel": WORK_SECONDS,
            "encryptionMinimumItems": 1,
            "requiredHitsBase": 1,
            "requiredHitsPerDifficulty": 0,
            "alertIntervalMinutes": 1,
            "alertChancePerLevel": 100,
        }
        self.api.call("PUT", path, {"version": saved["version"], **change})

    def make_products(self, access_code, cards):
        """Two products to collect, and one that was handed over."""
        session = self.signed_in(access_code)
        serum = self.make_product(session, "medical-chemistry-lab", [cards["salt"].pop(), cards["moss"].pop()])
        self.make_product(session, "biochemistry-lab", [cards["salt"].pop(), cards["root"].pop()])
        self.make_product(session, "technical-workbench", [cards["coil"].pop(), cards["cell"].pop()])
        self.hand_over(serum)

    def make_product(self, session, workbench, codes):
        path = f"/device/workbenches/{workbench}"
        bench = []
        for code in codes:
            card = self.api.call("POST", f"{path}/cards", {"code": code, "benchCardIds": bench}, session)
            bench = [*bench, card["properties"]["cardId"]]
        start = {"requestId": new_id(), "cardIds": bench, "sawFailureWarning": False}
        attempt = self.api.call("POST", f"{path}/attempts", start, session)["properties"]["attemptId"]
        return self.api.call("POST", f"{path}/attempts/{attempt}/result", {}, session)["properties"]["pickupCode"]

    def hand_over(self, pickup_code):
        listed = self.api.call("GET", "/workbench-products?all=true")["entities"]
        product = next(
            each["properties"]["productId"] for each in listed if each["properties"]["pickupCode"] == pickup_code
        )
        self.api.send("POST", "/workbench-products/print", {"printId": new_id(), "productIds": [product]})
        receipt = {"requestId": new_id(), "pickupCode": pickup_code}
        self.api.call("POST", f"/workbench-products/{product}/hand-over", receipt)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("language", choices=sorted(TEXTS))
    parser.add_argument("state", type=pathlib.Path, help="the JSON file to write for record.py")
    parser.add_argument("--api", default="http://127.0.0.1:5000")
    arguments = parser.parse_args()
    api = Api(arguments.api, os.environ["WIKI_ADMIN_PASSWORD"])
    state = {"language": arguments.language, **Seed(api, TEXTS[arguments.language]).run()}
    arguments.state.write_text(json.dumps(state, indent=2), encoding="utf-8")
    print("seeded", arguments.state)


if __name__ == "__main__":
    main()
