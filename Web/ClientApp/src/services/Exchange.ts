import Candlestick from '../models/Candlestick';
import CandlestickChart from '../models/CandlestickChart';
import Symbol from '../models/Symbol';

export default class Exchange {
    static async getCandlestickChartByExchangeSymbol(anExchange: string, aSymbol: string, aPrecision: number, anInterval: number, aDuration: number, isTraditionalCandlesticks: boolean): Promise<CandlestickChart> {
        const response = await fetch(`api/exchange/getcandlestickchart?anExchange=${anExchange}&aSymbol=${aSymbol}&aPrecision=${aPrecision}
            &anInterval=${anInterval}&aDuration=${aDuration}&isTraditionalCandlesticks=${isTraditionalCandlesticks}`);
        const json: CandlestickChart = await response.json();
        return json;
    }

    static async getSymbols(): Promise<Symbol[]> {
        const response = await fetch('api/exchange/getsymbols');
        const json: Symbol[] = await response.json();
        return json;
    }
}
