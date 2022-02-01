export default class MovingAverage {
    periods: number;
    value: number;
    movingAverageType: string;

    private constructor(
        anAmountOfPeriods: number,
        aValue: number,
        aMovingAverageType,
    ) {
        this.periods = anAmountOfPeriods;
        this.value = aValue;
        this.movingAverageType = aMovingAverageType;
    }

    static new(
        anAmountOfPeriods: number,
        aValue: number,
        aMovingAverageType: string,
    ): MovingAverage {
        return new MovingAverage(anAmountOfPeriods, aValue, aMovingAverageType);
    }
}

