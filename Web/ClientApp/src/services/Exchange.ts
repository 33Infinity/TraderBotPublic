import Candlestick from '../models/Candlestick';
import CandlestickChart from '../models/CandlestickChart';

export default class Exchange {
    static async getCandlestickChartByExchangeSymbol(anExchange: string, aSymbol: string): Promise<CandlestickChart> {
        const json = await fetch('api/candlestickchart/getcandlestickchart/?id=1');

    }
}
