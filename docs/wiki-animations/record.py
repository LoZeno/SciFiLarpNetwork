# /// script
# requires-python = ">=3.12"
# dependencies = ["pillow", "playwright==1.66.*", "segno"]
# ///
"""Records the animations of the wiki's Web app pages. See README.md."""

import argparse
import base64
import concurrent.futures
import json
import os
import pathlib
import time
import uuid

from playwright.sync_api import sync_playwright

import pictures
from recorder import HEIGHT, WIDTH, Recorder
from sample_texts import TEXTS
from scenes import SCENES

HERE = pathlib.Path(__file__).parent
LOCALES = {"en": "en-GB", "it": "it-IT"}


class Stage:
    """A device at the venue, with a character signed in when the scene needs one."""

    def __init__(self, browser, state, address, character=None, is_registered=True, network=0, name=None):
        self.browser = browser
        self.state = state
        self.address = address
        self.language = state["language"]
        self.texts = TEXTS[self.language]
        self.cards = state["cards"]
        self.access_codes = state["accessCodes"]
        labels = HERE.parents[1] / "Localization" / f"{self.language}.json"
        self.labels = json.loads(labels.read_text(encoding="utf-8"))
        context = browser.new_context(
            viewport={"width": WIDTH, "height": HEIGHT}, locale=LOCALES[self.language], base_url=address
        )
        context.add_init_script(f"localStorage.setItem('scifi-larp-network.locale', '{self.language}')")
        context.add_init_script(path=HERE / "camera.js")
        self.page = context.new_page()
        self.page.set_default_timeout(15000)
        self.recorder = None
        if is_registered:
            device = {"code": self.issue_registration_code(), "name": name or f"Stage {uuid.uuid4()}"}
            self._post("device/registration", device)
        if character is not None:
            sign_in = f"device/networks/{state['networks'][network]}/sign-in"
            self._post(sign_in, {"accessCode": self.access_codes[character]})

    def _post(self, path, body, headers=None):
        answer = self.page.context.request.post(f"/api/v1/{path}", data=body, headers=headers)
        if not answer.ok:
            raise RuntimeError(f"{path}: {answer.status} {answer.text()}")
        return answer

    def issue_registration_code(self):
        administrator = {"userName": "admin", "password": os.environ["WIKI_ADMIN_PASSWORD"]}
        token = self._post("admin/session", administrator).headers["authorization"]
        networks = {"networkIds": self.state["networks"]}
        issued = self._post("devices/registration-codes", networks, {"Authorization": token})
        return issued.json()["properties"]["code"]

    def other_device(self, character, path, name=None):
        other = Stage(self.browser, self.state, self.address, character, name=name)
        other.open(path)
        return other

    def open(self, path):
        self.page.goto(path)
        self.page.wait_for_load_state("networkidle")
        self.page.wait_for_timeout(1500)

    def text(self, key):
        return self.labels[key]

    def section(self, key):
        return self.page.get_by_role("region", name=self.text(key), exact=True)

    def scroll_to(self, section):
        """Leaves room under the section's title for what opens there."""
        self.section(section).evaluate("element => element.scrollIntoView({ block: 'start', behavior: 'smooth' })")
        self.pause(0.8)

    def button(self, key, section=None):
        """The button with that text, in the section with that title when others have the same button."""
        place = self.page if section is None else self.section(section)
        return place.get_by_role("button", name=self.text(key), exact=True)

    def field(self, key):
        return self.page.locator("input, textarea").and_(self.page.get_by_label(self.text(key), exact=True))

    def heading(self, key):
        return self.heading_named(self.text(key))

    def heading_named(self, name):
        return self.page.get_by_role("heading", name=name, exact=True)

    def navigation_link(self, key):
        return self.page.locator(".navigation-areas").get_by_role("link", name=self.text(key), exact=True)

    def row(self, title):
        return self.page.locator(".mailbox-row").filter(has_text=title)

    def tree_item(self, name):
        return self.page.locator(".tree-item").filter(has_text=name)

    def see(self, locator):
        locator.wait_for(timeout=20000)

    def pause(self, seconds):
        self.page.wait_for_timeout(seconds * 1000)

    def point_at(self, locator):
        self.see(locator)
        locator.evaluate("element => element.scrollIntoView({ block: 'nearest', behavior: 'smooth' })")
        locator.click(trial=True)
        box = locator.bounding_box()
        if self.recorder is not None:
            self.recorder.move_to(box["x"] + box["width"] / 2, box["y"] + box["height"] / 2)

    def click(self, locator):
        self.point_at(locator)
        if self.recorder is None:
            locator.click()
        else:
            self.pause(0.15)
            self.recorder.click()

    def type(self, field, text):
        self.click(field)
        field.press_sequentially(text, delay=45)
        self.pause(0.3)

    def write_over(self, field, text):
        """Replaces what the field says."""
        self.click(field)
        field.press("Control+A")
        self.pause(0.3)
        field.press_sequentially(text, delay=45)
        self.pause(0.3)

    def scan(self, button, qr_text, section=None):
        """Opens the scanner, then holds a card with the QR code in front of the camera."""
        self.click(self.button(button, section))
        self.see(self.button("scanner.stopCamera"))
        if section is not None:
            self.scroll_to(section)
        self.pause(0.8)
        card = base64.b64encode(pictures.card(qr_text)).decode()
        self.page.evaluate("address => wikiCamera.show(address)", f"data:image/png;base64,{card}")
        self.button("scanner.stopCamera").wait_for(state="detached")
        self.page.evaluate("wikiCamera.clear()")


def record(name, state, address, folder, width):
    started = time.time()
    scene = SCENES[name]
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch()
        stage = Stage(browser, state, address, scene.character, scene.is_registered, scene.network)
        if scene.prepare is not None:
            scene.prepare(stage)
        stage.open(scene.start)
        stage.recorder = Recorder(stage.page)
        stage.recorder.start()
        try:
            scene.play(stage)
        except Exception:
            stage.page.screenshot(path=folder / f"{name}-failed.png")
            raise
        stage.recorder.stop()
        browser.close()
    path = folder / f"{name}-happy-path.webp"
    stage.recorder.save(path, width)
    seconds = stage.recorder.stopped_at - stage.recorder.started_at
    return f"{path.name}: {seconds:.0f} s, {path.stat().st_size / 1e6:.1f} MB, made in {time.time() - started:.0f} s"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("state", type=pathlib.Path, help="the JSON file seed.py wrote")
    parser.add_argument("folder", type=pathlib.Path, help="where the animations go")
    parser.add_argument("scenes", nargs="*", metavar="scene", help=f"all when left out: {', '.join(SCENES)}")
    parser.add_argument("--web", default="http://127.0.0.1:4173", help="the address of the web client")
    parser.add_argument("--width", type=int, default=880)
    parser.add_argument("--jobs", type=int, default=4, help="how many scenes to record at once")
    arguments = parser.parse_args()
    state = json.loads(arguments.state.read_text(encoding="utf-8"))
    arguments.folder.mkdir(parents=True, exist_ok=True)
    settings = (state, arguments.web, arguments.folder, arguments.width)
    failures = 0
    with concurrent.futures.ProcessPoolExecutor(arguments.jobs) as pool:
        recordings = {pool.submit(record, name, *settings): name for name in arguments.scenes or SCENES}
        for recording in concurrent.futures.as_completed(recordings):
            try:
                print(recording.result(), flush=True)
            except Exception as error:
                failures += 1
                print(f"{recordings[recording]} FAILED: {error}", flush=True)
    raise SystemExit(1 if failures else 0)


if __name__ == "__main__":
    main()
