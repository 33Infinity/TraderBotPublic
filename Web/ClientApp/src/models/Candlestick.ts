export default class Candlestick {
    dateTimeOpen: Date;
    dateTimeClose: Date;
    open: number;
    close: number;
    low: number;
    high: number;
    volume: number;
    rsi: number;

    private constructor(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number,
        anRsi: number
    ) {
        this.dateTimeOpen = aDateTimeOpen;
        this.dateTimeClose = aDateTimeClose;
        this.open = anOpening;
        this.close = aClosing;
        this.low = aLow;
        this.high = aHigh;
        this.volume = aVolume;
        this.rsi = anRsi;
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
    ): Candlestick {
        return new Candlestick(aDateTimeOpen, aDateTimeClose, anOpening, aClosing, aLow, aHigh, aVolume, anRsi);
    }
}
