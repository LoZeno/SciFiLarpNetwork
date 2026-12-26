"""Records a page while a scene plays in it, and saves the recording with a mouse pointer as an animated picture."""

import base64
import bisect
import io
import itertools
import time

from PIL import Image, ImageDraw

WIDTH, HEIGHT = 1100, 820
FRAMES_PER_SECOND = 60
LAST_FRAME_MILLISECONDS = 2500
CLICK_SECONDS = 0.4
POINTER = [(0, 0), (0, 22), (5, 17), (9, 26), (13, 24), (9, 16), (16, 16)]


class Recorder:
    def __init__(self, page):
        self.page = page
        self.session = page.context.new_cdp_session(page)
        self.session.on("Page.screencastFrame", self._keep_frame)
        self.frames = []
        self.moves = [(0.0, WIDTH * 0.6, HEIGHT * 0.7)]
        self.clicks = []

    def _keep_frame(self, event):
        self.frames.append((event["metadata"]["timestamp"], event["data"]))
        self.session.send("Page.screencastFrameAck", {"sessionId": event["sessionId"]})

    def start(self):
        self.session.send(
            "Page.startScreencast", {"format": "jpeg", "quality": 100, "maxWidth": WIDTH, "maxHeight": HEIGHT}
        )
        self.started_at = time.time()

    def stop(self):
        self.stopped_at = time.time()
        self.session.remove_listener("Page.screencastFrame", self._keep_frame)
        self.session.send("Page.stopScreencast")

    def move_to(self, x, y, seconds=0.5):
        """Glides, so that a viewer can follow the pointer."""
        _, from_x, from_y = self.moves[-1]
        started = time.time()
        self.moves.append((started, from_x, from_y))
        while (part := min(1, (time.time() - started) / seconds)) < 1:
            self._move(from_x + (x - from_x) * _ease(part), from_y + (y - from_y) * _ease(part))
            self.page.wait_for_timeout(1000 / FRAMES_PER_SECOND)
        self._move(x, y)

    def _move(self, x, y):
        self.page.mouse.move(x, y)
        self.moves.append((time.time(), x, y))

    def click(self):
        self.clicks.append(time.time())
        self.page.mouse.down()
        self.page.wait_for_timeout(60)
        self.page.mouse.up()

    def save(self, path, width):
        size = (width, round(HEIGHT * width / WIDTH))
        looks = self._looks()
        starts = [number for number, look in enumerate(looks) if number == 0 or look != looks[number - 1]]
        first, *others = [self._picture(*looks[number]).resize(size, Image.Resampling.LANCZOS) for number in starts]
        times = [round(number * 1000 / FRAMES_PER_SECOND) for number in starts]
        durations = [end - start for start, end in itertools.pairwise(times)] + [LAST_FRAME_MILLISECONDS]
        options = {"quality": 80, "method": 4, "kmin": 31, "kmax": 60}
        first.save(path, save_all=True, append_images=others, duration=durations, loop=0, **options)

    def _looks(self):
        """What each frame shows: the captured frame, where the pointer is and how wide the ring of a click is."""
        times = [when for when, _ in self.frames]
        looks = []
        for number in range(int((self.stopped_at - self.started_at) * FRAMES_PER_SECOND)):
            when = self.started_at + (number + 1) / FRAMES_PER_SECOND
            captured = max(0, bisect.bisect_right(times, when) - 1)
            looks.append((captured, self._pointer_at(when), self._ring_at(when)))
        return looks

    def _pointer_at(self, when):
        after = bisect.bisect_right([move[0] for move in self.moves], when)
        from_when, from_x, from_y = self.moves[after - 1]
        if after == len(self.moves):
            return from_x, from_y
        to_when, to_x, to_y = self.moves[after]
        part = (when - from_when) / (to_when - from_when)
        return from_x + (to_x - from_x) * part, from_y + (to_y - from_y) * part

    def _ring_at(self, when):
        clicked = next((when - click for click in self.clicks if 0 <= when - click < CLICK_SECONDS), None)
        return None if clicked is None else 10 + 24 * clicked / CLICK_SECONDS

    def _picture(self, captured, pointer, ring):
        picture = Image.open(io.BytesIO(base64.b64decode(self.frames[captured][1]))).convert("RGB")
        x, y = pointer
        draw = ImageDraw.Draw(picture)
        if ring is not None:
            draw.ellipse((x - ring, y - ring, x + ring, y + ring), outline="#ffd84a", width=4)
        draw.polygon([(x + dx, y + dy) for dx, dy in POINTER], fill="#ffffff", outline="#000000", width=2)
        return picture


def _ease(part):
    return part * part * (3 - 2 * part)
