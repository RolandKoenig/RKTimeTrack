# Issue
Changes on the frontend like changing the category, the name, the effort or the description trigger an update call to
the backend instantly. I want to throttle it wich the following logic:
 - Wait 1 second after the last update
 - If the user changes the category, the name, the effort or the description again, wait another 1 second
 - If first change and incremental changes lead to mor than 5 seconds without a backend update, trigger the update
 - If the user changes the currently selected day, week or the page, trigger the update immediately