# Sample data (Week 9)

`shipments.csv` is the test file for **UC5, CSV bulk import**. All names, phone numbers and addresses are fictional
(phone numbers use the reserved 020 7946 range).

| Line | Tracking number | What happens | Why |
|------|-----------------|--------------|-----|
| 2–5, 12, 13, 15 | APX-90260001–04, 08, 09, 11 | Created (201) | valid rows |
| 6 | APX-10000001 | Refused by the API: **409** | the tracking number already exists (development data) |
| 7 | APX-12AB | Invalid on the device | tracking number must be APX- and 8 digits |
| 8 | APX-90260005 | Invalid on the device | weight 85 kg is over the 70 kg limit |
| 9 | APX-90260006 | Invalid on the device | phone number is not valid |
| 10 | APX-90260007 | Invalid on the device | city is empty |
| 11 | APX-90260002 | Invalid on the device | same tracking number twice in the file |
| 14 | APX-90260010 | Invalid on the device | weight is not a number |

Import it a second time to see a 409 on every row that was created the first time.
