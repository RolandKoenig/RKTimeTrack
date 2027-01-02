# Issue
On 2027-01-02 the start page shows "Year 2027, Week 53", but the current calendar week is week 53 of **2026**.

The problem is not only the heading: 2027 has no week 53, so the page shows and edits the days
2028-01-03 to 2028-01-09 instead of 2026-12-28 to 2027-01-03.

Expected behavior:
 - The start page shows the calendar week that contains the current day, together with the year this calendar week belongs to
 - On 2027-01-01 to 2027-01-03 this is week 53 of 2026
 - From 2027-01-04 on this is week 1 of 2027
