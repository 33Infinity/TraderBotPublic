export default class Candlestick {
    dateTimeOpen: Date;
    dateTimeClose: Date;
    opening: number;
    closing: number;
    low: number;
    high: number;
    volume: number;

    private constructor(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number
    ) {
        this.dateTimeOpen = aDateTimeOpen;
        this.dateTimeClose = aDateTimeClose;
        this.opening = anOpening;
        this.closing = aClosing;
        this.low = aLow;
        this.high = aHigh;
        this.volume = aVolume;
    }

    static New(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number
    ): Candlestick {
        return new Candlestick(aDateTimeOpen, aDateTimeClose, anOpening, aClosing, aLow, aHigh, aVolume);
    }
}
