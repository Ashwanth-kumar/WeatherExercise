# AI usage notes

## 1. AI tools used

I used Claude (Anthropic) as a coding assistant. It helped set up the solution, wrote a large part of
the backend, tests and UI, and ran the builds and tests. I also had it take screenshots of the
running UI so I could check how things looked.

## 2. Prompts that helped the most

1. I started by giving it the full exercise PDF and asking for help with the assessment. Having all
   the requirements up front meant the plan covered every acceptance criterion from the start.
2. "Parse these date formats into ISO and treat impossible dates like April 31 as invalid, without
   depending on the machine's culture." This pushed the code towards `DateOnly.TryParseExact` with a
   fixed list of formats and invariant culture, instead of a loose `DateTime.TryParse`.
3. "Handle network/API failures, empty data and dates with no data so one bad date never fails the
   whole response." This is where the per-entry `status`/`error` design came from, along with the
   retry rules: retry on 5xx, 429 and timeouts, but not on other 4xx errors.

## 3. Where the AI got it wrong, and how I caught it

**Leaking internal error details.** The first version of the Open-Meteo client copied
`HttpRequestException.Message` straight into the API response. When I ran the API on a restricted
network, the response showed an internal proxy address, which would be an information leak in a real
system. I changed it to log the full exception on the server and return a generic "A network error
occurred" message, and added a unit test to make sure the raw exception text never reaches the result.

**Losing precision in the UI.** The number formatter rounded everything to one decimal, so 0.12 inch
of rain showed up as "0.1 inch". The tests didn't catch this because they only covered sorting and
filtering. I noticed it while looking at the UI with real data. I switched precipitation to two
decimals and added a test for it.

**Things I checked instead of trusting.** I compared the Open-Meteo response model against the
published API docs (`daily`, `daily_units`, and the `{ "error": true, "reason": ... }` error shape)
rather than assuming the generated model was right.

## 4. What I wrote or decided myself, and why

- I chose to return invalid dates in a separate `invalidDates` list instead of mixing them in with
  the weather results. That way the UI can show them clearly, and the main list only has real dates.
- I decided to cache only successful results. If a request fails, I want the next run to try again
  rather than keep serving a saved error.
- I went with Fahrenheit and inches because the location is Dallas, and those are the units people
  there would expect.
- I went through the date-parsing rules and the error-handling flow line by line, because those are
  the parts most likely to break, and I wanted to understand them fully.
