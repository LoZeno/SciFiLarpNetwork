// Default hacking plug card template. Print on both sides of the paper, turned on the long edge: the odd pages hold the
// outside of the cards and the even pages the inside. Cut out the cards, fold them like a book and stick the back, which is
// empty, to the prop. The front has the name and the QR code; inside, the left page has what the plug does and the right
// page the code to type. The card data and the localized labels come from cards.json;
// docs/architecture/hacking-plug-cards.md describes its structure.
#let data = json("cards.json")
#let labels = data.labels

#let card-width = 105mm
#let card-height = 297mm / 4
#let card-padding = 5mm
#let smallest-text = 5pt
#let cut-line = 0.3pt + luma(160)
#let fold-line = (paint: luma(160), thickness: 0.3pt, dash: "dashed")

#set document(title: labels.documentTitle)
#set page(paper: "a4", margin: 0pt)
#set text(font: "Libertinus Serif", size: 11pt, lang: data.language)
#set par(spacing: 0.6em, leading: 0.45em)

// Bold text that is shrunk, half a point at a time, until it fits the width of the page and the given height. Non-breaking
// spaces become normal ones, and a long run of characters may break anywhere, so that the text never crosses the fold.
#let fit(largest, height, body) = layout(available => {
  let breakable = (
    body
      .replace(regex("[\t\u{A0}\u{2007}\u{202F}]"), " ")
      .replace(regex("\S{12,}"), run => run.text.clusters().join("\u{200B}"))
  )
  let line(size) = block(width: available.width, text(size: size, weight: "bold", breakable))
  let sizes = range(int(largest.pt() * 2), int(smallest-text.pt() * 2) - 1, step: -1).map(half => half * 0.5pt)
  let size = sizes.find(size => measure(line(size)).height <= height)
  if size != none { line(size) } else { block(height: height, clip: true, line(smallest-text)) }
})

#let front(card) = align(center + horizon, stack(
  spacing: 4mm,
  fit(14pt, 14mm, card.name),
  image(bytes(card.qrSvg), format: "svg", width: 42mm),
))

#let back(card) = []

#let detail(label, value) = stack(spacing: 1.5mm, text(size: 8pt, upper(label)), fit(12pt, 10mm, value))

#let details-page(card) = align(horizon, stack(
  spacing: 4mm,
  detail(labels.kind, card.kind),
  detail(labels.strength, card.strength),
  detail(labels.usageMode, card.usageMode),
  ..if card.uses != none { (detail(labels.uses, str(card.uses)),) },
))

#let code-page(card) = align(center + horizon, {
  text(size: 8pt, upper(labels.code))
  parbreak()
  text(font: "DejaVu Sans Mono", size: 14pt, weight: "bold", card.code)
})

// One page of the sheet: every card is a row of two pages, and the fold runs between them.
#let side(cards, left-page, right-page, stroke: none) = grid(
  columns: (card-width, card-width),
  rows: card-height,
  stroke: stroke,
  ..cards.map(card => (left-page(card), right-page(card))).flatten().map(body =>
    block(width: 100%, height: 100%, inset: card-padding, body)),
)

// Lines are only on the outside: a printer that shifts the second side a little then leaves no line beside the cut.
#let outside-lines(column, row) = (
  y: cut-line,
  left: if column == 0 { cut-line } else { fold-line },
  right: if column == 0 { fold-line } else { cut-line },
)

#for (index, sheet-cards) in data.cards.chunks(4).enumerate() {
  if index > 0 { pagebreak() }
  side(sheet-cards, back, front, stroke: outside-lines)
  pagebreak()
  side(sheet-cards, details-page, code-page)
}
