// Runs in the page before the web client: a camera that sees an empty desk until `wikiCamera.show` puts a card on it.
(() => {
  const slideMilliseconds = 500;
  const framesPerSecond = 60;
  const canvas = document.createElement('canvas');
  canvas.width = 640;
  canvas.height = 480;
  const context = canvas.getContext('2d');
  let card = null;
  let shownAt = 0;

  function draw() {
    context.fillStyle = '#4a4038';
    context.fillRect(0, 0, canvas.width, canvas.height);
    if (card !== null) {
      // The hand is never quite still: the scanner cannot read some codes from one exact position.
      const now = performance.now();
      const left = Math.max(0, 1 - (now - shownAt) / slideMilliseconds);
      context.save();
      context.translate(canvas.width / 2, canvas.height * (0.5 + left));
      context.rotate(Math.sin(now / 370) * 0.03);
      const size = 1 + Math.sin(now / 530) * 0.05;
      context.scale(size, size);
      context.drawImage(card, -card.width / 2, -card.height / 2);
      context.restore();
    }
  }

  window.wikiCamera = {
    async show(address) {
      const image = new Image();
      image.src = address;
      await image.decode();
      shownAt = performance.now();
      card = image;
    },
    clear() {
      card = null;
    },
  };
  const devices = navigator.mediaDevices;
  devices.getUserMedia = async () => {
    draw();
    const drawing = setInterval(draw, 1000 / framesPerSecond);
    const stream = canvas.captureStream(framesPerSecond);
    const [track] = stream.getVideoTracks();
    const stop = track.stop.bind(track);
    track.stop = () => {
      clearInterval(drawing);
      stop();
    };
    return stream;
  };
  devices.enumerateDevices = async () => [
    { kind: 'videoinput', deviceId: 'wiki', groupId: 'wiki', label: 'Camera' },
  ];
})();
