"""What happens in each animation: the happy path of the main thing a page of the web client is for."""

import itertools
import re
import secrets
import string
from collections.abc import Callable
from dataclasses import dataclass

HOME = "/networks/core-planets/home"
TYPED_KEYS = "accessgranted"
REMOTE_NETWORK = "Frontier Relay"


@dataclass(frozen=True)
class Scene:
    play: Callable
    start: str
    character: str | None = None
    prepare: Callable | None = None
    is_registered: bool = True
    network: int = 0


def page_of(name):
    return f"/networks/core-planets/{name}"


def overview(stage):
    stage.pause(1)
    for area in ("mailbox.title", "storage.title", "navigation.home"):
        stage.click(stage.button("navigation.heading"))
        stage.pause(0.6)
        stage.click(stage.navigation_link(area))
        stage.pause(1.6)


def issue_registration_code(stage):
    stage.registration_code = stage.issue_registration_code()


def device_registration(stage):
    stage.pause(0.8)
    stage.type(stage.field("deviceRegistration.code"), stage.registration_code)
    stage.type(stage.field("deviceRegistration.deviceName"), stage.texts["device"])
    stage.click(stage.button("deviceRegistration.register"))
    stage.see(stage.button("deviceRegistration.continue"))
    stage.pause(1.6)
    stage.click(stage.button("deviceRegistration.continue"))
    stage.see(stage.heading("networkSelection.title"))
    stage.pause(1)


def network_selection(stage):
    tiles = stage.page.locator(".network-tile")
    for index in range(1, tiles.count()):
        stage.point_at(tiles.nth(index))
        stage.pause(0.5)
    stage.click(tiles.first)
    stage.see(stage.button("networkSignIn.scan"))
    stage.pause(1.2)


def arrive_home(stage):
    stage.page.wait_for_url(f"**{HOME}")
    stage.see(stage.page.locator("main.page-region a").last)
    stage.pause(2)


def network_sign_in(stage):
    stage.pause(0.8)
    stage.scan("networkSignIn.scan", stage.access_codes["Kira Nox"])
    arrive_home(stage)


def sign_in_credentials(stage):
    password = secrets.token_urlsafe(9)
    stage.pause(0.6)
    stage.type(stage.field("networkSignIn.accessCode"), stage.access_codes["Jade Moro"])
    stage.type(stage.field("networkSignIn.userName"), "jade")
    stage.type(stage.field("networkSignIn.password"), password)
    stage.type(stage.field("accounts.confirmPassword"), password)
    stage.click(stage.button("networkSignIn.createCredentials"))
    arrive_home(stage)


def character_home(stage):
    stage.pause(1)
    tiles = stage.page.locator("main.page-region a")
    for name in ("contacts.title", "storage.title", "medicalAnalysis.medicalAnalysis"):
        stage.point_at(tiles.filter(has_text=stage.text(name)))
        stage.pause(0.5)
    stage.click(tiles.filter(has_text=stage.text("newsFeed.title")))
    stage.see(stage.row(stage.texts["strike"][0]))
    stage.pause(1.2)


def messages(stage):
    stage.pause(1)
    stage.click(stage.row(stage.texts["manifest"][0]))
    stage.see(stage.button("mailbox.reply"))
    stage.pause(2)
    stage.click(stage.button("mailbox.reply"))
    stage.pause(0.8)
    stage.type(stage.field("messages.body"), stage.texts["reply"])
    stage.click(stage.button("mailbox.send"))
    stage.see(stage.page.get_by_text(stage.text("mailbox.messageSent")).first)
    stage.pause(1)


def news(stage):
    stage.pause(1)
    stage.click(stage.row(stage.texts["strike"][0]))
    stage.see(stage.button("common.close"))
    stage.pause(2.5)
    stage.click(stage.button("common.close"))
    stage.pause(1)


def contacts(stage):
    name, notes = stage.texts["contact"]
    stage.pause(0.8)
    stage.click(stage.button("contacts.add"))
    stage.pause(0.6)
    stage.type(stage.field("contacts.name"), name)
    stage.type(stage.field("contacts.address"), "#vex-tarn@core-planets")
    stage.type(stage.field("contacts.notes"), notes)
    stage.click(stage.button("common.save"))
    stage.see(stage.page.get_by_text(name).first)
    stage.pause(1.5)


def storage(stage):
    title, body = stage.texts["new_file"]
    stage.pause(0.8)
    stage.click(stage.button("storage.addFile"))
    stage.pause(0.6)
    stage.type(stage.field("storage.fileTitle"), title)
    stage.type(stage.field("storage.body"), body)
    stage.click(stage.button("common.save"))
    stage.see(stage.page.get_by_text(title, exact=True).first)
    stage.pause(1.5)


def datapads(stage):
    stage.pause(0.8)
    stage.scan("datapadReader.scan", stage.cards["datapad"][0])
    stage.click(stage.tree_item(stage.texts["security"]))
    stage.pause(0.6)
    stage.click(stage.tree_item(stage.texts["station_map"][0]))
    stage.see(stage.button("common.close"))
    stage.pause(1.5)


def read_to_the_end(stage):
    stage.pause(1.5)
    stage.point_at(stage.button("common.close"))
    stage.pause(1)


def identify_item(stage):
    stage.pause(0.8)
    stage.scan("itemIdentification.scan", stage.cards["pistol"][0])
    stage.see(stage.heading_named(stage.texts["pistol"][0]))
    read_to_the_end(stage)


def identify_substance(stage):
    stage.pause(0.8)
    stage.scan("substanceIdentification.scan", stage.cards["serum"][0])
    stage.see(stage.heading_named(stage.texts["serum"][0]))
    read_to_the_end(stage)


def medical_analysis(stage):
    stage.pause(0.8)
    stage.scan("medicalAnalysis.scan", stage.cards["blood"][0])
    stage.see(stage.page.get_by_text(stage.texts["fever"][1]))
    stage.pause(1.5)


def make_product(*parts, card=0):
    """Two scenes with a part in common need a different `card` each, since the work uses it up."""

    def play(stage):
        stage.pause(0.8)
        for part in parts:
            stage.scan("workbenches.scanCard", stage.cards[part][card])
            stage.see(stage.page.get_by_role("listitem").filter(has_text=stage.texts[part]))
            stage.pause(0.6)
        stage.click(stage.button("workbenches.make"))
        stage.see(stage.page.locator(".pickup-code"))
        stage.pause(1.5)

    return play


def ask_for_encryption(stage):
    """Another character asks for help on their own device, and waits there."""
    owner = stage.other_device("Kira Nox", page_of("storage"))
    owner.click(owner.tree_item(owner.texts["supplies"][0]))
    owner.click(owner.button("encryption.encrypt"))
    code = owner.page.locator(".encryption-code strong")
    owner.see(code)
    stage.request_code = code.inner_text()


def computer(stage):
    stage.pause(0.8)
    stage.scan("computer.scan", stage.request_code)
    play_encryption(stage, "computer.levelGiven")


def computer_datapad_encryption(stage):
    stage.pause(0.8)
    stage.scan("datapadReader.scan", stage.cards["open_drive"][0], "computer.encryptDatapad")
    stage.see(stage.heading_named(stage.texts["open_drive"]))
    stage.scroll_to("computer.encryptDatapad")
    name = stage.text("computer.encryptItem").replace("{0}", stage.texts["shipments"])
    stage.click(stage.page.get_by_role("button", name=name, exact=True))
    play_encryption(stage, "computer.newLevel")


def play_encryption(stage, level_field):
    level = stage.page.get_by_role("combobox", name=stage.text(level_field))
    stage.point_at(level)
    stage.pause(0.6)
    level.select_option("2")
    stage.pause(1)
    stage.click(stage.button("computer.start"))
    stage.click(stage.page.locator(".hacking-terminal"))
    # A little slower than the keystroke cap, so that every key counts.
    for key in itertools.cycle(TYPED_KEYS):
        if stage.page.locator("progress").evaluate("bar => bar.value === bar.max"):
            break
        stage.page.keyboard.press(key)
        stage.pause(0.35)
    stage.see(stage.page.locator(".hacking-outcome"))
    stage.pause(1)


def computer_hacking(stage):
    stage.pause(0.8)
    stage.scan("datapadReader.scan", stage.cards["protected_datapad"][0], "computer.hackDatapad")
    stage.see(stage.heading_named(stage.texts["protected_datapad"]))
    stage.scroll_to("computer.hackDatapad")
    name = stage.text("computer.hackItem").replace("{0}", stage.texts["protected_datapad"])
    stage.click(stage.page.get_by_role("button", name=name, exact=True))
    win_hacking_challenge(stage)
    stage.see(stage.tree_item(stage.texts["deals"]))
    stage.scroll_to("computer.hackDatapad")
    stage.click(stage.tree_item(stage.texts["deals"]))
    stage.click(stage.tree_item(stage.texts["ambush"][0]))
    stage.see(stage.button("storage.saveToStorage"))
    stage.pause(4)


def computer_remote_hacking(stage):
    stage.pause(0.8)
    stage.scroll_to("computer.remoteHacking")
    stage.pause(0.6)
    name = stage.text("computer.hackNetwork").replace("{0}", REMOTE_NETWORK)
    stage.click(stage.page.get_by_role("button", name=name, exact=True))
    win_hacking_challenge(stage)
    stage.see(stage.heading("breach.nodes"))
    stage.pause(2)
    stage.click(stage.button("breach.leave"))
    stage.see(stage.heading("computer.remoteHacking"))
    stage.pause(1.5)


def be_hacked(stage):
    """A hacker reads a file on another device, and stays inside until the character gets the alert."""
    stage.open("/networks/free-traders/home")
    name = stage.texts["breached_device"].replace("{0}", str(secrets.randbelow(900) + 100))
    hacker = stage.other_device(None, "/networks/free-traders/sign-in", name)
    break_in(hacker, "Rook Ansel")
    nodes = hacker.page.locator(".node-row").filter(has_text="teo-varr")
    hacker.click(nodes.filter(has_text=hacker.text("breach.storage")))
    hacker.click(hacker.tree_item(hacker.texts["supplies"][0]))
    stage.alert = stage.text("breachAlerts.breached").replace("{0}", name)
    # The alert comes by itself, a minute after the network opened.
    notice_of(stage).wait_for(timeout=120000)


def notice_of(stage):
    return stage.page.locator(".bar-notice-text").filter(has_text=stage.alert)


def computer_breach_alerts(stage):
    stage.pause(0.8)
    stage.point_at(notice_of(stage))
    stage.pause(1)
    stage.click(stage.button("navigation.heading"))
    stage.pause(0.6)
    stage.click(stage.navigation_link("computer.title"))
    stage.see(stage.heading_named(stage.alert))
    stage.pause(1.2)
    stage.click(stage.button("breachAlerts.track"))
    win_hacking_challenge(stage, "breachAlerts.trackSucceeded", "breachAlerts.trackFailed")
    stage.point_at(stage.page.get_by_text(stage.texts["supplies"][0], exact=True))
    stage.pause(3)


def win_hacking_challenge(stage, won_text="hacking.complete", lost_text="hacking.denied"):
    stage.click(stage.button("hacking.startNow"))
    stage.see(stage.page.locator(".hacking-terminal"))
    won = stage.heading(won_text)
    lost = stage.heading(lost_text)
    # Every key the terminal takes, so that the hidden hits come soon.
    for key in itertools.cycle(string.ascii_lowercase + string.digits):
        if won.is_visible():
            break
        if lost.is_visible():
            raise RuntimeError("The hacking challenge was lost by chance. Record the scene again on a new database.")
        stage.page.keyboard.press(key)
        stage.pause(0.35)
    stage.pause(1)
    stage.click(stage.button("common.close"))


def break_in(stage, hacker):
    stage.click(stage.page.get_by_role("link", name=stage.text("networkSignIn.hackingAccess"), exact=True))
    stage.scan("networkSignIn.scan", stage.access_codes[hacker])
    stage.click(stage.button("hacking.startChallenge"))
    win_hacking_challenge(stage)
    stage.see(stage.heading("breach.nodes"))


def hacking_access(stage):
    stage.pause(0.8)
    break_in(stage, "Odo Rell")
    stage.pause(1)
    stage.click(stage.page.locator(".node-row").filter(has_text="nia-sol").filter(has_text=stage.text("breach.inbox")))
    win_hacking_challenge(stage)
    stage.point_at(stage.page.get_by_role("link", name=stage.text("mailbox.sent"), exact=True))
    stage.pause(1)
    stage.click(stage.button("breach.backToNodes"))
    stage.point_at(stage.page.get_by_text(stage.text("breach.open"), exact=True))
    stage.pause(1.5)


def already_inside(hacker):
    def prepare(stage):
        stage.open("/networks/frontier/sign-in")
        break_in(stage, hacker)

    return prepare


def break_in_with_a_datapad(hacker, datapad):
    def prepare(stage):
        already_inside(hacker)(stage)
        stage.scan("datapadReader.scan", stage.cards[datapad][0])
        stage.see(stage.page.get_by_text(stage.texts[datapad], exact=True))

    return prepare


def copy_to(stage, datapad):
    copy = stage.button("breach.copyToDatapad")
    stage.see(copy)
    stage.pause(4)
    stage.click(copy)
    stage.see(stage.page.get_by_text(stage.text("breach.copied").replace("{0}", stage.texts[datapad])))
    stage.pause(1.5)


def breached_storage(stage):
    stage.pause(0.8)
    nodes = stage.page.locator(".node-row").filter(has_text="nia-sol")
    stage.click(nodes.filter(has_text=stage.text("breach.storage")))
    stage.pause(1)
    stage.click(stage.tree_item(stage.texts["accounts"]))
    win_hacking_challenge(stage)
    stage.click(stage.tree_item(stage.texts["payoffs"][0]))
    copy_to(stage, "empty_drive")


def breached_inbox(stage):
    stage.pause(0.8)
    nodes = stage.page.locator(".node-row").filter(has_text="nia-sol")
    stage.click(nodes.filter(has_text=stage.text("breach.inbox")))
    win_hacking_challenge(stage)
    stage.pause(1)
    stage.click(stage.page.locator(".mailbox-row").filter(has_text=stage.text("breach.hidden")))
    win_hacking_challenge(stage)
    copy_to(stage, "second_drive")


def breached_news(stage):
    title, body = stage.texts["false_convoy"]
    stage.pause(0.8)
    stage.click(stage.row(stage.texts["convoy"][0]))
    stage.see(stage.button("breach.changeStory"))
    stage.pause(2)
    stage.click(stage.button("breach.changeStory"))
    win_hacking_challenge(stage)
    stage.write_over(stage.field("news.title"), title)
    # A label search would also read the text that the field already holds.
    stage.write_over(stage.page.get_by_role("textbox", name=stage.text("news.body"), exact=True), body)
    stage.pause(1)
    stage.click(stage.button("common.save"))
    stage.see(stage.page.get_by_text(stage.text("breach.storyChanged")).first)
    stage.pause(3)


def planted_story(stage):
    plant(stage, "planted")
    stage.point_at(stage.row(stage.texts["planted"][0]))
    stage.pause(3)


def plant(stage, story):
    title, byline, body = stage.texts[story]
    stage.pause(0.8)
    stage.click(stage.button("breach.plantStory"))
    stage.see(stage.button("hacking.startChallenge"))
    stage.pause(1.5)
    stage.click(stage.button("hacking.startChallenge"))
    win_hacking_challenge(stage)
    stage.write_over(stage.field("news.title"), title)
    stage.write_over(stage.field("news.byline"), byline)
    stage.write_over(stage.page.get_by_role("textbox", name=stage.text("news.body"), exact=True), body)
    stage.pause(1)
    stage.click(stage.button("breach.plantStory"))
    stage.see(stage.page.get_by_text(stage.text("breach.storyPlanted")).first)


def be_lied_to(stage):
    """A hacker plants a story in the news of the character's network, and goes away."""
    hacker = stage.other_device(None, "/networks/frontier/sign-in")
    break_in(hacker, "Ivo Strand")
    plant(hacker, "false_leak")
    hacker.page.close()


def flagged_story(stage):
    stage.pause(1)
    stage.click(stage.row(stage.texts["false_leak"][0]))
    stage.see(stage.button("newsFeed.flagAsFake"))
    stage.pause(2)
    stage.click(stage.button("newsFeed.flagAsFake"))
    question = stage.page.get_by_role("alert")
    stage.see(question)
    stage.pause(1.5)
    stage.click(question.get_by_role("button", name=stage.text("newsFeed.flagAsFake"), exact=True))
    stage.see(stage.heading("newsFeed.flaggedAsFake"))
    stage.pause(2)
    stage.click(stage.button("common.close"))
    stage.point_at(stage.page.locator(".news-fake-mark"))
    stage.pause(2)


def my_products(stage):
    stage.pause(1.5)
    stage.click(stage.page.get_by_text(stage.text("workbenches.showAll"), exact=True))
    stage.see(stage.page.get_by_text(stage.text("workbenches.stateHandedOver")).first)
    stage.pause(1.5)


def about(stage):
    stage.pause(0.8)
    stage.click(stage.page.get_by_role("link", name=stage.text("about.title"), exact=True))
    stage.see(stage.page.get_by_text(re.compile(r"\+[0-9a-f]{7}")).first)
    stage.pause(1.5)


SCENES = {
    "web-overview": Scene(overview, HOME, "Kira Nox"),
    "device-registration": Scene(
        device_registration, "/device-registration", prepare=issue_registration_code, is_registered=False
    ),
    "network-selection": Scene(network_selection, "/networks"),
    "network-sign-in": Scene(network_sign_in, page_of("sign-in")),
    # A network that the hacker does not have.
    "hacking-access": Scene(hacking_access, "/networks/frontier/sign-in"),
    # Each with a hacker of its own, because a character has one breach of a network at a time.
    "breached-storage": Scene(
        breached_storage,
        "/networks/frontier/hacking-access",
        prepare=break_in_with_a_datapad("Sable Rin", "empty_drive"),
    ),
    "breached-inbox": Scene(
        breached_inbox,
        "/networks/frontier/hacking-access",
        prepare=break_in_with_a_datapad("Mako Dray", "second_drive"),
    ),
    "breached-news": Scene(breached_news, "/networks/frontier/hacking-access", prepare=already_inside("Lio Venn")),
    "planted-story": Scene(planted_story, "/networks/frontier/hacking-access", prepare=already_inside("Zara Quill")),
    "web-flagged-story": Scene(
        flagged_story, "/networks/frontier/news", "Nia Sol", prepare=be_lied_to, network=2
    ),
    "sign-in-credentials": Scene(sign_in_credentials, page_of("create-credentials")),
    "character-home": Scene(character_home, HOME, "Kira Nox"),
    "messages": Scene(messages, page_of("mailbox"), "Kira Nox"),
    "web-news": Scene(news, page_of("news"), "Kira Nox"),
    "contacts": Scene(contacts, page_of("contacts"), "Kira Nox"),
    "storage": Scene(storage, page_of("storage"), "Kira Nox"),
    "web-datapads": Scene(datapads, page_of("datapads"), "Kira Nox"),
    # A character identifies one card at a time, and scenes play side by side, so these two need different characters.
    "web-identify-item": Scene(identify_item, page_of("identify-item"), "Jade Moro"),
    "web-identify-substance": Scene(identify_substance, page_of("identify-substance"), "Kira Nox"),
    "web-medical-analysis": Scene(medical_analysis, page_of("medical-analysis"), "Odo Rell"),
    "web-medical-chemistry-lab": Scene(make_product("salt", "moss"), page_of("medical-chemistry-lab"), "Vex Tarn"),
    "web-biochemistry-lab": Scene(make_product("salt", "root", card=1), page_of("biochemistry-lab"), "Jade Moro"),
    "web-technical-workbench": Scene(make_product("coil", "cell"), page_of("technical-workbench"), "Tomas Ferro"),
    "web-computer": Scene(computer, page_of("computer"), "Vex Tarn", prepare=ask_for_encryption),
    "web-computer-datapad-encryption": Scene(computer_datapad_encryption, page_of("computer"), "Jade Moro"),
    "web-computer-hacking": Scene(computer_hacking, page_of("computer"), "Odo Rell"),
    "web-computer-remote-hacking": Scene(computer_remote_hacking, page_of("computer"), "Cass Orlan"),
    # A network that the hacker does not have, and that no other scene breaks into.
    "web-computer-breach-alerts": Scene(
        computer_breach_alerts, "/networks/free-traders/home", "Tomas Ferro", prepare=be_hacked, network=1
    ),
    "web-my-products": Scene(my_products, page_of("my-products"), "Odo Rell"),
    "about": Scene(about, HOME, "Kira Nox"),
}
