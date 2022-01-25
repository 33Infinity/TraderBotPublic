import Candlestick from './Candlestick';

export default class CandlestickChart {
    exchange: string;
    symbol: string;
    candlesticks: Candlestick[];
    supportLine: number;
    resistanceLine: number;
    high: number;
    low: number;

    private constructor(
        anExchange: string,
        aSymbol: string,
        someCandlesticks: Candlestick[],
        aSupportLine: number,
        aResistanceLine: number,
        aHigh: number,
        aLow: number,
    ) {
        this.exchange = anExchange;
        this.symbol = aSymbol;
        this.candlesticks = someCandlesticks;
        this.supportLine = aSupportLine;
        this.resistanceLine = aResistanceLine;
        this.high = aHigh;
        this.low = aLow;
    }

    static new(
        anExchange: string,
        aSymbol: string,
        someCandlesticks: Candlestick[],
        aSupportLine: number,
        aResistanceLine: number,
        aHigh: number,
        aLow: number,
    ): CandlestickChart {
        return new CandlestickChart(anExchange, aSymbol, someCandlesticks, aSupportLine, aResistanceLine, aHigh, aLow);
    }

    static empty(): CandlestickChart {
        return new CandlestickChart('', '', [], 0, 0, 0, 0);
    }
}
