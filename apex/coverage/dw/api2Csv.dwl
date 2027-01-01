%dw 2.0
input payload application/csv
output application/json
---
payload filter ($.keep == "yes") map (row) -> { name: upper(row.name) }
