# Issue
Currently, TimeTrackingPage is the main url and does not change the url event when navigatiing between different calendar weeks. We want
to change that to the following:
 - / points to TimeTrackingPage and the current calendar week (as of now)
 - /timetracking/{year}/{week} points to TimeTrackingPage and the given calendar week

Goal is that we can point to a specific year and calendar week using a unique url.

if the week specified in the url does not exist, we want to redirect to the first (on vlalues below 1) a or the last (on values above max) calendar week.

We do only allow years starting from the first year in the database and one year in advance to the current year.
If the year specified in the url does not exist, we want to redirect to the first year in the database (years lower than that) or the last year in the database + 1 (years higher than that).