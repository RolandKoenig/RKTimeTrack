/**
 * A calendar week, identified by year and week number.
 */
export interface YearAndWeek {
    year: number;
    week: number;
}

/**
 * Clamps the given year into the range minYear..maxYear (inclusive).
 */
export function clampYear(year: number, minYear: number, maxYear: number): number {
    if (!Number.isFinite(year)) { return minYear; }
    if (year < minYear) { return minYear; }
    if (year > maxYear) { return maxYear; }
    return year;
}

/**
 * Clamps the given week number into the range 1..maxWeekNumber (inclusive).
 */
export function clampWeek(week: number, maxWeekNumber: number): number {
    if (!Number.isFinite(week)) { return 1; }
    if (week < 1) { return 1; }
    if (week > maxWeekNumber) { return maxWeekNumber; }
    return week;
}

/**
 * Parses a route parameter into an integer. Returns NaN if this is not possible.
 */
export function parseRouteNumber(value: string | string[] | undefined): number {
    const singleValue = Array.isArray(value) ? value[0] : value;
    if (!singleValue) { return NaN; }
    if (!/^\d+$/.test(singleValue)) { return NaN; }
    return parseInt(singleValue, 10);
}
