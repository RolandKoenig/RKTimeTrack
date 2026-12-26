import { describe, it, expect } from 'vitest'
import { clampWeek, clampYear, parseRouteNumber } from '../week-navigation-util'

describe('clampYear', () => {
    it('keeps years inside the range', () => {
        expect(clampYear(2024, 2022, 2025)).toBe(2024);
        expect(clampYear(2022, 2022, 2025)).toBe(2022);
        expect(clampYear(2025, 2022, 2025)).toBe(2025);
    });

    it('clamps years below the range to the min year', () => {
        expect(clampYear(2000, 2022, 2025)).toBe(2022);
        expect(clampYear(0, 2022, 2025)).toBe(2022);
    });

    it('clamps years above the range to the max year', () => {
        expect(clampYear(2100, 2022, 2025)).toBe(2025);
    });

    it('uses the min year for invalid values', () => {
        expect(clampYear(NaN, 2022, 2025)).toBe(2022);
    });
});

describe('clampWeek', () => {
    it('keeps weeks inside the range', () => {
        expect(clampWeek(1, 52)).toBe(1);
        expect(clampWeek(30, 52)).toBe(30);
        expect(clampWeek(53, 53)).toBe(53);
    });

    it('clamps weeks below 1 to the first week', () => {
        expect(clampWeek(0, 52)).toBe(1);
        expect(clampWeek(-5, 52)).toBe(1);
    });

    it('clamps weeks above the max to the last week', () => {
        expect(clampWeek(60, 52)).toBe(52);
        expect(clampWeek(53, 52)).toBe(52);
        expect(clampWeek(60, 53)).toBe(53);
    });

    it('uses the first week for invalid values', () => {
        expect(clampWeek(NaN, 52)).toBe(1);
    });
});

describe('parseRouteNumber', () => {
    it('parses digits', () => {
        expect(parseRouteNumber('2024')).toBe(2024);
        expect(parseRouteNumber('007')).toBe(7);
        expect(parseRouteNumber(['12'])).toBe(12);
    });

    it('returns NaN for invalid values', () => {
        expect(parseRouteNumber(undefined)).toBeNaN();
        expect(parseRouteNumber('')).toBeNaN();
        expect(parseRouteNumber('abc')).toBeNaN();
        expect(parseRouteNumber('-1')).toBeNaN();
        expect(parseRouteNumber([])).toBeNaN();
    });
});
