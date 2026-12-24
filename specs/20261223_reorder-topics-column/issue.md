# Issue
The topics displayed in the Topics page (/topics) on the frontend are sorted just like in the source topics file. I want them to be ordered by following criteria:
 - Entries with Category=Projekte first, ordered by their name
   - Name for projects is in the pattern yyyy-nnnn where yyyy is the year (like 2026) and nnnn is just a number (like 0001)
   - Start with newsest projects (2026-0005 first, then 2026-004, ...)
 - Other entries are ordered alphabetically, first by Category, second by Name