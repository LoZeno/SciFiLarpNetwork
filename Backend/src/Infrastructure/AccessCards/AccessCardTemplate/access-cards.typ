// Default network access card template. The card data and the localized labels come from cards.json;
// docs/architecture/access-cards.md describes its structure.
#let data = json("cards.json")
#let labels = data.labels

#let card-width = 105mm
#let card-height = 297mm / 4
#let card-padding = 5mm
#let qr-column = 36mm
#let largest-text = 11pt
#let smallest-text = 5pt

#set document(title: labels.documentTitle)
#set page(paper: "a4", margin: 0pt)
#set text(font: "Libertinus Serif", size: largest-text, lang: data.language)
#set par(spacing: 0.6em, leading: 0.45em)

// Shrinks the body, half a point at a time, until it fits; below the smallest size it is cut and ends with "…".
#let fit-to-box(body) = layout(available => {
  let fits(size) = measure(block(width: available.width, text(size: size, body))).height <= available.height
  let sizes = range(int(largest-text.pt() * 2), int(smallest-text.pt() * 2) - 1, step: -1).map(half => half * 0.5pt)
  let size = sizes.find(fits)
  if size != none {
    text(size: size, body)
  } else {
    block(width: available.width, height: available.height, {
      block(height: available.height, clip: true, text(size: smallest-text, body))
      place(bottom + right, box(fill: white, inset: (left: 2pt, top: 1pt), text(size: largest-text)[…]))
    })
  }
})

#let qr-code(card) = align(center, image(bytes(card.qrSvg), format: "svg", width: 30mm))

#let details(card) = fit-to-box({
  text(size: 0.6em, upper(labels.card))
  parbreak()
  text(weight: "bold", card.eventName)
  parbreak()
  [\##card.characterNumber]
  if card.title != none [ #card.title]
  linebreak()
  text(size: 1.3em, weight: "bold", card.characterName)
  parbreak()
  text(size: 0.8em)[*#labels.validity:* #card.validity.from – #card.validity.to]
})

#let front(card) = grid(
  columns: (qr-column, 1fr), column-gutter: 4mm, rows: 100%, align(horizon, qr-code(card)), details(card),
)

// The typed code is on the back, so nobody can read it while the player holds the QR code up to a camera.
#let back(card) = align(center + horizon, {
  text(size: 8pt, upper(labels.accessCode))
  parbreak()
  text(font: "DejaVu Sans Mono", size: 14pt, weight: "bold", card.accessCode)
})

#let card-cell(body) = block(width: 100%, height: 100%, inset: card-padding, body)

#for (index, page-cards) in data.cards.chunks(4).enumerate() {
  if index > 0 { pagebreak() }
  grid(
    columns: (card-width, card-width),
    rows: card-height,
    stroke: 0.3pt + luma(160),
    ..page-cards.map(card => (card-cell(front(card)), card-cell(back(card)))).flatten(),
  )
}
