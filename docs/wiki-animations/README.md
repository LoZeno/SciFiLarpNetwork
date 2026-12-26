# Wiki animations

Each page of the [wiki](https://github.com/LoZeno/SciFiLarpNetwork/wiki)'s **Web app** section starts with one animation of its screen, in English on the English page and in Italian on the Italian one. These scripts make them, so that a screen that changes can be recorded again. The animations themselves are kept in the wiki's repository, under `images/en` and `images/it`.

An animation shows only the happy path of the main thing the page is for. [`scenes.py`](scenes.py) says what happens in each.

| File | What it does |
| --- | --- |
| `seed.py` | Fills an empty database with sample data, through the API |
| `sample_texts.py` | What the sample data says, in English and Italian |
| `record.py` | Plays the scenes in the real web client and saves them |
| `scenes.py` | The scenes |
| `recorder.py` | Captures the page, and draws the mouse pointer and its clicks |
| `camera.js` | Stands in for the camera, so that a scene can hold up a card |
| `pictures.py` | Draws the cards and the pictures of the sample products |

## Record the animations

You need [uv](https://docs.astral.sh/uv/), which installs what the scripts import, and the [development prerequisites](../../README.md#development-prerequisites). Do this once for each language, with a new database each time: a scene uses up what it plays with, such as unread messages and cards.

1. Create an empty database and point `ConnectionStrings__EventStore` at it. Never use one with data you want to keep.
2. Create the first administrator with the name `admin`, as in [Run the backend](../../README.md#run-the-backend), and put the password in the `WIKI_ADMIN_PASSWORD` environment variable.
3. Raise the limits that a recording would hit, then start the backend on port `5000`:
   - `DeviceRegistration__RateLimit__PermitLimit=1000`
   - `NetworkSignIn__RateLimit__PermitLimit=1000`
   - `AdministratorSignIn__RateLimit__PermitLimit=1000`
4. In `Frontend`, run `npm run build` and `npm run preview`. The web client is then on port `4173`.
5. From the repository root, for English:

   ```text
   uv run --with "playwright==1.66.*" playwright install chromium
   uv run docs/wiki-animations/seed.py en state.json
   uv run docs/wiki-animations/record.py state.json animations/en
   ```

   For Italian, use `it`. The state file holds access codes of the sample characters: do not commit it.
6. Look at every animation, then copy them into the wiki's `images/en` or `images/it`.

To record only some scenes, name them: `record.py state.json animations/en messages storage`. Other options are `--web`, `--jobs` and `--width`.

The animations are WebP files with 60 frames per second. A GIF cannot go that fast, and is many times bigger. A computer that is too busy misses frames: use a lower `--jobs` when an animation is not smooth.
