import Candlestick from '../models/Candlestick';
import CandlestickChart from '../models/CandlestickChart';
import Symbol from '../models/Symbol';

export default class Exchange {
    static async getCandlestickChartByExchangeSymbol(anExchange: string, aSymbol: string, aPrecision: number, anInterval: number, aDuration: number): Promise<CandlestickChart> {
        const response = await fetch('api/exchange/getcandlestickchart/?id=1');
        const json = await response.text;
        return CandlestickChart.new("", "", []);
        //return JSON.parse(json): CandlestickChart;
        //let obj: MyObj = JSON.parse('{ "myString": "string", "myNumber": 4 }');
    }

    static async getSymbols(): Promise<Symbol[]> {
        const response = await fetch('api/exchange/getsymbols');
        const json: Symbol[] = await response.json();
        return json;
    }
}
