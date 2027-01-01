# REGAL RP — АЗС v13

Approved by Кирилл 01 Jan 2027, 22:58 +07. The preview has the station logo, actual station number and street on the left, vehicle image inside a real E–F fuel arc, title above the arc, and model name on the right. The only lower controls are litres, 10/20/full, slider, total and cash confirmation. No merchandise, fuel grade picker, card payments, nitro, condition or invented values. Existing government-only budget action remains visible only for eligible server offers.

## Display data and safety

`StationFuel.Open` sends the exact offer's snapshot together with its one-use token. The CEF cannot choose the seller, price, vehicle or cash amount. Settlement continues through the unchanged `petrol.buy` authorization and transaction paths. Display bounds: min(free tank capacity, station stock, available cash / unit price, integer-total cap). Full is selectable only when a whole tank can be purchased; the budget button is independent of personal cash but requires the server's actual eligible quote. A quantity selection does not commit anything until the explicit confirm click. Stale and duplicate callbacks cannot act on a newer offer.

Station identity is coordinate-gated, not invented from numeric business ID. The client uses the real station ID and native GTA street for the exact quoted station position, or existing business address if available. Unknown/moved positions show a neutral fuel-pump glyph and "АЗС", not a fictional brand. Known names are cross-checked against the REGAL baseline database/main.sql station coordinates and these location sources:
- https://gamesatlas.io/gta-5/locations/stores/ (LTD South Los Santos, Little Seoul, Mirror Park, western station; RON at freeway)
- https://gamesatlas.io/gta-5/locations/landmarks/page/2/ (RON Davis and Globe Oil Mt Gordo)
- https://gamesatlas.io/gta-5/locations/landmarks/page/3/ (Globe Oil South Los Santos)
- https://thegta.wiki/wiki/sandys-gas-station/ (Alhambra/Marina)
- https://ryzestore.com/en/gta-v-map/gas-stations (Sandy Shores coordinates)
- https://www.grandtheftwiki.com/Xero (Xero at Strawberry/Capital Blvd).
The five existing logo reconstructions were taken from the owner's previously delivered REGAL logo archive. The display is never used for transaction identity.

Exact vehicle art is from the existing vehicle-art resolver and packaged model assets; there is no fabricated photo for unknown models. The runtime adapter accepts an exact known model string from the offer; numeric model hashes resolve to native labels only when the label hashes back to that vehicle, with native localized title as a display fallback.

No new DB migration, no live character data, no in-game GTA test. Tests use synthetic quotes including small stock, low cash, exact one-use actions and government scope. Actual server and CEF builds plus browser verification are required before publication.
