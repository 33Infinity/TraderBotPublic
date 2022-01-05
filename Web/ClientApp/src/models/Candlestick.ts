export default class Candlestick {
    dateTimeOpen: Date;
    dateTimeClose: Date;
    open: number;
    close: number;
    low: number;
    high: number;
    volume: number;
    rsi: number;
    ma7: number;
    ma25: number;

    private constructor(
        aDateTimeOpen: Date,
        aDateTimeClose: Date,
        anOpening: number,
        aClosing: number,
        aLow: number,
        aHigh: number,
        aVolume: number,
        anRsi: number,
        anMA7: number,
        anMA25: number,
    ) {
        this.dateTimeOpen = aDateTimeOpen;
        this.dateTimeClose = aDateTimeClose;
        this.open = anOpening;
        this.close = aClosing;
        this.low = aLow;
        this.high = aHigh;
        this.volume = aVolume;
        this.rsi = anRsi;
        this.ma7 = anMA7;
        this.ma25 = anMA25;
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
        anMA25: number,
    ): Candlestick {
        return new Candlestick(aDateTimeOpen, aDateTimeClose, anOpening, aClosing, aLow, aHigh, aVolume, anRsi, anMA7, anMA25);
    }
}
