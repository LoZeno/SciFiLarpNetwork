/**
 * Franchise-neutral emblems drawn as flat-shaded facets around (0, 0), about 160 units in radius.
 * Each facet's grey comes from its outward normal against a light from the upper left, which makes
 * the emblem look raised or sunken without SVG filters.
 */

const light = normalize({ x: -0.6, y: -0.8 });
const edgeColour = "#5C5C5C";

export const emblems = { star, phoenix, cogwheel, octagons };

function star() {
  const radius = 160;
  const pinch = radius * 0.13;
  const tips = [
    { x: 0, y: -radius },
    { x: radius, y: 0 },
    { x: 0, y: radius },
    { x: -radius, y: 0 },
  ];
  return tips.flatMap((tip, index) => {
    const next = tips[(index + 1) % tips.length];
    const control = { x: Math.sign(tip.x + next.x) * pinch, y: Math.sign(tip.y + next.y) * pinch };
    return starQuadrant(tip, control, next);
  }).join("");
}

function starQuadrant(tip, control, next) {
  const middle = add(add(scale(tip, 0.25), scale(control, 0.5)), scale(next, 0.25));
  const firstControl = scale(add(tip, control), 0.5);
  const secondControl = scale(add(control, next), 0.5);
  return [
    facet(`M0 0L${point(tip)}Q${point(firstControl)} ${point(middle)}Z`, ridgeNormal(tip, middle)),
    facet(`M0 0L${point(middle)}Q${point(secondControl)} ${point(next)}Z`, ridgeNormal(next, middle)),
  ];
}

function ridgeNormal(axis, side) {
  const direction = normalize(axis);
  return normalize(subtract(side, scale(direction, dot(side, direction))));
}

const leftWing = [
  { root: { x: -58, y: 30 }, control: { x: -112, y: 64 }, tip: { x: -118, y: 44 }, width: 11 },
  { root: { x: -60, y: 18 }, control: { x: -144, y: 36 }, tip: { x: -162, y: 12 }, width: 13 },
  { root: { x: -60, y: 6 }, control: { x: -164, y: -4 }, tip: { x: -192, y: -32 }, width: 14 },
  { root: { x: -58, y: -6 }, control: { x: -164, y: -46 }, tip: { x: -196, y: -90 }, width: 15 },
  { root: { x: -55, y: -18 }, control: { x: -144, y: -90 }, tip: { x: -166, y: -156 }, width: 15 },
  { root: { x: -50, y: -26 }, control: { x: -110, y: -116 }, tip: { x: -108, y: -190 }, width: 14 },
  { root: { x: -42, y: -30 }, control: { x: -70, y: -70 }, tip: { x: -86, y: -114 }, width: 9 },
];

const leftTail = [
  { root: { x: -20, y: 80 }, control: { x: -52, y: 114 }, tip: { x: -70, y: 102 }, width: 8 },
  { root: { x: -8, y: 92 }, control: { x: -32, y: 140 }, tip: { x: -16, y: 178 }, width: 9 },
];

const centreTail = { root: { x: 0, y: 95 }, control: { x: 0, y: 150 }, tip: { x: 0, y: 194 }, width: 5 };

const crest = [
  { root: { x: 0, y: -92 }, control: { x: 18, y: -122 }, tip: { x: 46, y: -114 }, width: 5 },
  { root: { x: 6, y: -84 }, control: { x: 24, y: -98 }, tip: { x: 46, y: -90 }, width: 5 },
];

const leftCovert = [
  { x: -36, y: -42 },
  { x: -62, y: -32 },
  { x: -72, y: 8 },
  { x: -62, y: 40 },
  { x: -34, y: 32 },
];

const body = [
  { x: 0, y: -48 },
  { x: 18, y: -40 },
  { x: 36, y: -15 },
  { x: 48, y: 15 },
  { x: 46, y: 45 },
  { x: 32, y: 72 },
  { x: 14, y: 90 },
  { x: 0, y: 96 },
  { x: -14, y: 90 },
  { x: -32, y: 72 },
  { x: -46, y: 45 },
  { x: -48, y: 15 },
  { x: -36, y: -15 },
  { x: -18, y: -40 },
];

const head = [
  { x: 12, y: -40 },
  { x: 14, y: -70 },
  { x: 6, y: -90 },
  { x: -8, y: -96 },
  { x: -22, y: -92 },
  { x: -34, y: -82 },
  { x: -48, y: -72 },
  { x: -40, y: -66 },
  { x: -28, y: -66 },
  { x: -16, y: -56 },
  { x: -14, y: -40 },
];

function phoenix() {
  const feathers = [...leftWing, ...leftTail];
  const silhouette = [
    ...feathers.map(sickleOutline),
    ...feathers.map(mirrorFeather).map(sickleOutline),
    sickleOutline(centreTail),
    path(leftCovert),
    path(leftCovert.map(mirror)),
    path(body),
    path(head),
    ...crest.map(sickleOutline),
  ]
    .map((d) => `<path d="${d}"/>`)
    .join("");
  return `<g transform="scale(0.92)">
<g fill="#000000" opacity="0.55" transform="translate(5 6)">${silhouette}</g>
<g fill="#FFFFFF" opacity="0.9" transform="translate(-2.5 -2.5)">${silhouette}</g>
<g fill="url(#emblem-flat)">${silhouette}</g>
<path d="M-26 -84L-12 -88L-16 -80Z" fill="#555555"/>
</g>`;
}

function sickleOutline({ root, control, tip, width }) {
  const across = normalize({ x: -(tip.y - root.y), y: tip.x - root.x });
  const side = (sideways) => ({
    atRoot: add(root, scale(across, width * 0.7 * sideways)),
    atControl: add(control, scale(across, width * 1.5 * sideways)),
  });
  const left = side(1);
  const right = side(-1);
  return `M${point(left.atRoot)}Q${point(left.atControl)} ${point(tip)}Q${point(right.atControl)} ${point(right.atRoot)}Z`;
}

function mirrorFeather(feather) {
  return { ...feather, root: mirror(feather.root), control: mirror(feather.control), tip: mirror(feather.tip) };
}

function mirror({ x, y }) {
  return { x: -x, y };
}

function cogwheel() {
  const outline = Array.from({ length: 8 }, (_, index) => index * 45).flatMap((angle) => [
    polar(122, angle - 15),
    polar(162, angle - 10),
    polar(162, angle + 10),
    polar(122, angle + 15),
  ]);
  return [
    raised(outline, 12),
    sunken(regularPolygon(8, 90, 22.5), 10),
    raised(regularPolygon(8, 70, 22.5), 12),
    sunken(regularPolygon(4, 24, 45), 6),
  ].join("");
}

function octagons() {
  const rings = [158, 110, 62].map((radius) => regularPolygon(8, radius, 22.5));
  const sections = rings.flatMap((outer, band) =>
    outer.map((corner, index) => {
      const nextCorner = outer[(index + 1) % 8];
      const inner = rings[band + 1];
      const polygon = inner
        ? [corner, nextCorner, inner[(index + 1) % 8], inner[index]]
        : [corner, nextCorner, { x: 0, y: 0 }];
      const shrunk = inset(polygon, 3);
      return (index + band) % 2 === 0 ? raised(shrunk, 9) : sunken(shrunk, 7);
    }),
  );
  return [shape(regularPolygon(8, 164, 22.5), "#5E5E5E"), ...sections].join("");
}

function raised(polygon, bevel) {
  return bevelled(polygon, bevel, 1, "url(#emblem-face-raised)");
}

function sunken(polygon, bevel) {
  return bevelled(polygon, bevel, -1, "url(#emblem-face-sunken)");
}

function bevelled(polygon, bevel, facing, faceFill) {
  const top = inset(polygon, bevel);
  const walls = polygon.map((corner, index) => {
    const next = polygon[(index + 1) % polygon.length];
    const normal = scale(outwardNormal(polygon, corner, next), facing);
    return facet(path([corner, next, top[(index + 1) % top.length], top[index]]), normal);
  });
  return [...walls, shape(top, faceFill)].join("");
}

function facet(d, normal) {
  const shade = Math.round(178 + 72 * dot(normalize(normal), light));
  const grey = shade.toString(16).padStart(2, "0");
  return `<path d="${d}" fill="#${grey}${grey}${grey}" stroke="${edgeColour}" stroke-width="1" stroke-linejoin="round"/>`;
}

function shape(polygon, fill) {
  return `<path d="${path(polygon)}" fill="${fill}" stroke="${edgeColour}" stroke-width="1" stroke-linejoin="round"/>`;
}

function inset(polygon, distance) {
  const orientation = Math.sign(signedArea(polygon));
  return polygon.map((corner, index) => {
    const previous = polygon[(index + polygon.length - 1) % polygon.length];
    const next = polygon[(index + 1) % polygon.length];
    const first = inwardNormal(previous, corner, orientation);
    const second = inwardNormal(corner, next, orientation);
    const bisector = normalize(add(first, second));
    return add(corner, scale(bisector, distance / dot(bisector, first)));
  });
}

function outwardNormal(polygon, from, to) {
  return scale(inwardNormal(from, to, Math.sign(signedArea(polygon))), -1);
}

function inwardNormal(from, to, orientation) {
  const edge = normalize(subtract(to, from));
  return scale({ x: -edge.y, y: edge.x }, orientation);
}

function signedArea(polygon) {
  return polygon.reduce((sum, corner, index) => {
    const next = polygon[(index + 1) % polygon.length];
    return sum + corner.x * next.y - next.x * corner.y;
  }, 0);
}

function regularPolygon(sides, radius, startAngle) {
  return Array.from({ length: sides }, (_, index) => polar(radius, startAngle + (index * 360) / sides));
}

function polar(radius, degrees) {
  const radians = (degrees * Math.PI) / 180;
  return { x: radius * Math.cos(radians), y: radius * Math.sin(radians) };
}

function path(polygon) {
  return `M${polygon.map(point).join("L")}Z`;
}

export function point({ x, y }) {
  return `${round(x)} ${round(y)}`;
}

export function round(value) {
  return String(Math.round(value * 10) / 10);
}

function add(a, b) {
  return { x: a.x + b.x, y: a.y + b.y };
}

function subtract(a, b) {
  return { x: a.x - b.x, y: a.y - b.y };
}

function scale(a, factor) {
  return { x: a.x * factor, y: a.y * factor };
}

function dot(a, b) {
  return a.x * b.x + a.y * b.y;
}

function normalize(a) {
  const length = Math.hypot(a.x, a.y);
  return length === 0 ? { x: 0, y: 0 } : scale(a, 1 / length);
}
