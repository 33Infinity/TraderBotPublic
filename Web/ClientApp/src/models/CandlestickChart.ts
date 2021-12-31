import Candlestick from './Candlestick';

export default class CandlestickChart {
    exchange: string;
    symbol: string;
    candlesticks: Candlestick[];

    private constructor(
        anExchange: string,
        aSymbol: string,
        someCandlesticks: Candlestick[],
    ) {
        this.exchange = anExchange;
        this.symbol = aSymbol;
        this.candlesticks = someCandlesticks;
    }

    static new(
        anExchange: string,
        aSymbol: string,
        someCandlesticks: Candlestick[]
    ): CandlestickChart {
        return new CandlestickChart(anExchange, aSymbol, someCandlesticks);
    }

    static empty(): CandlestickChart {
        return new CandlestickChart('', '', []);
    }
}
