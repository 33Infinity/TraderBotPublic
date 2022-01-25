import MovingAverage from './MovingAverage';

export default class Candlestick {
    dateTimeOpen: Date;
    dateTimeClose: Date;
    open: number;
    close: number;
    low: number;
    high: number;
    volume: number;
    rsi: number;
    movingAverages: MovingAverage[];

    private constructor(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number,
        anRsi: number,
        someMovingAverages: MovingAverage[],
    ) {
        this.dateTimeOpen = aDateTimeOpen;
        this.dateTimeClose = aDateTimeClose;
        this.open = anOpening;
        this.close = aClosing;
        this.low = aLow;
        this.high = aHigh;
        this.volume = aVolume;
        this.rsi = anRsi;
        this.movingAverages = someMovingAverages;
    }

    static new(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number,
        anRsi: number,
        anMA7: number,
        someMovingAverages: MovingAverage[],
    ): Candlestick {
        return new Candlestick(aDateTimeOpen, aDateTimeClose, anOpening, aClosing, aLow, aHigh, aVolume, anRsi, someMovingAverages);
    }
}
