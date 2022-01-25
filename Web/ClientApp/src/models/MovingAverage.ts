export default class MovingAverage {
    periods: number;
    value: number;

    private constructor(
        anAmountOfPeriods: number,
        aValue: number,
    ) {
        this.periods = anAmountOfPeriods;
        this.value = aValue;
    }

    static new(
        anAmountOfPeriods: number,
        aValue: number,
    ): MovingAverage {
        return new MovingAverage(anAmountOfPeriods, aValue);
    }
}

