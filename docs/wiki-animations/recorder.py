"""Records a page while a scene plays in it, and saves the recording with a mouse pointer as an animated picture."""

import base64
import bisect
import io
import time

from PIL import Image, ImageDraw

WIDTH, HEIGHT = 1100, 820
FRAMES_PER_SECOND = 10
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
        self.session.send("Page.startScreencast", {"format": "png", "maxWidth": WIDTH, "maxHeight": HEIGHT})
        self.started_at = time.time()

    def stop(self):
        self.stopped_at = time.time()
        self.session.remove_listener("Page.screencastFrame", self._keep_frame)
        self.session.send("Page.stopScreencast")

    def move_to(self, x, y, seconds=0.5):
        """Glides, so that a viewer can follow the pointer."""
        _, from_x, from_y = self.moves[-1]
        started = time.time()
        while (part := min(1, (time.time() - started) / seconds)) < 1:
            self._move(from_x + (x - from_x) * _ease(part), from_y + (y - from_y) * _ease(part))
            self.page.wait_for_timeout(25)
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
        """Saves the recording as WebP, or as GIF when the path says so."""
        height = round(HEIGHT * width / WIDTH)
        pictures = [picture.resize((width, height), Image.Resampling.LANCZOS) for picture in self._pictures()]
        durations = [1000 // FRAMES_PER_SECOND] * (len(pictures) - 1) + [LAST_FRAME_MILLISECONDS]
        first, *others = pictures
        options = {"quality": 80, "method": 4} if path.suffix == ".webp" else {"optimize": True}
        first.save(path, save_all=True, append_images=others, duration=durations, loop=0, **options)

    def _pictures(self):
        times = [when for when, _ in self.frames]
        count = int((self.stopped_at - self.started_at) * FRAMES_PER_SECOND)
        decoded, last_index = None, None
        for number in range(count):
            when = self.started_at + (number + 1) / FRAMES_PER_SECOND
            index = max(0, bisect.bisect_right(times, when) - 1)
            if index != last_index:
                decoded = Image.open(io.BytesIO(base64.b64decode(self.frames[index][1]))).convert("RGB")
                last_index = index
            picture = decoded.copy()
            self._draw_pointer(picture, when)
            yield picture

    def _draw_pointer(self, picture, when):
        index = max(0, bisect.bisect_right([move[0] for move in self.moves], when) - 1)
        _, x, y = self.moves[index]
        draw = ImageDraw.Draw(picture)
        clicked = next((when - click for click in self.clicks if 0 <= when - click < CLICK_SECONDS), None)
        if clicked is not None:
            radius = 10 + 24 * clicked / CLICK_SECONDS
            draw.ellipse((x - radius, y - radius, x + radius, y + radius), outline="#ffd84a", width=4)
        draw.polygon([(x + dx, y + dy) for dx, dy in POINTER], fill="#ffffff", outline="#000000", width=2)


def _ease(part):
    return part * part * (3 - 2 * part)
