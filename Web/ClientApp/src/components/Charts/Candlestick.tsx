import ArrayUtils from '../../utils/Array';
import CandlestickModel from '../../models/Candlestick';
import CandlestickChartModel from '../../models/CandlestickChart';
import ExchangeService from '../../services/Exchange';
import React, { useState, useEffect } from 'react';
import ReactApexChart from "react-apexcharts";
import Symbol from '../../models/Symbol';
import { ApexOptions } from 'apexcharts';
import { SingleSelect } from 'react-select-material-ui';

const candlestickLengths: string[] = ['1m', '5m', '15m', '1h'];
const coreCurrency = 'USD';

function mapCandlestickLength(aLength: string):number {
    switch (aLength) {
        case '1m':
            return 1;
        case '5m':
            return 5;
        case '15m':
            return 15;
        case '1h':
            return 60;
        default:
            return 5;
    }
}

function mapCandlestickDuration(aLength: string): number {
    switch (aLength) {
        case '1m':
            return 288;
        case '5m':
            return 1440;
        case '15m':
            return 4320;
        case '1h':
            return 10080;
        default:
            return 5;
    }
}

interface Props {
    symbols: Symbol[],
}

const CandlestickChart: React.FC<Props> = (props: Props) => {
    const [candlestickLength, setCandlestickLength] = useState('5m');
    const [symbol, setSymbol] = useState('');
    const [exchange, setExchange] = useState('');
    const [precision, setPrecision] = useState(0);
    const [candlestickChart, setCandlestickChart] = useState<CandlestickChartModel>(CandlestickChartModel.empty);


    const { symbols } = props;
    const symbolOptions = symbols.filter(eachSymbol => eachSymbol.exchange === exchange).map(eachSymbol => eachSymbol.name);
    const exchangeOptions = symbols.map(eachSymbol => eachSymbol.exchange).filter(ArrayUtils.onlyUnique);

    const exchangeChange = (value: string) => setExchange(value);
    const symbolChange = (value: string) => {
        let foundPrecision = symbols.find(eachSymbol => eachSymbol.name === value)?.precision;
        foundPrecision = foundPrecision ? foundPrecision : 0;
        setPrecision(foundPrecision);
        setSymbol(value);
        fetchCandlestickData(exchange, value, foundPrecision, candlestickLength);
    }
    const candlestickLengthChange = (value: string) => setCandlestickLength(value);

    async function fetchCandlestickData(anExchange: string, aSymbol: string, aPrecision: number, aCandlestickLength: string) {
        let candlestickChart: CandlestickChartModel = CandlestickChartModel.empty();
        if (anExchange === '' || aSymbol === '') {
            setCandlestickChart(CandlestickChartModel.empty());
            return;
        }
        candlestickChart = await ExchangeService.getCandlestickChartByExchangeSymbol(anExchange, aSymbol, aPrecision, mapCandlestickLength(aCandlestickLength), mapCandlestickDuration(aCandlestickLength));
        setCandlestickChart(candlestickChart);
    }

    useEffect(() => {
        const interval = setInterval(() => {
            //fetchCandlestickData(exchange, symbol);
        }, 10000);
        return () => clearInterval(interval);
    }, []);

    const data = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: new Date(eachCandlestick.dateTimeOpen).getTime(),
            y: [eachCandlestick.open, eachCandlestick.high, eachCandlestick.low, eachCandlestick.close]
        }
    });

    const series = [{
        name: 'candle',
        type: 'candlestick',
        data: data,
    }];
    //{
    //    name: 'line1',
    //    type: 'line',
    //    color: '#F44336',
    //    data: [
    //        {
    //            x: new Date(1538778600000),
    //            y: 6604
    //        }, {
    //            x: new Date(1538782200000),
    //            y: 6602
    //        }, {
    //            x: new Date(1538814600000),
    //            y: 6607
    //        }, {
    //            x: new Date(1538884800000),
    //            y: 6620
    //        }
    //    ]
    //},  {
    //    name: 'line2',
    //    type: 'line',
    //    data: [
    //        {
    //            x: new Date(1538778600000),
    //            y: 6609
    //        }, {
    //            x: new Date(1538782200000),
    //            y: 6610
    //        }, {
    //            x: new Date(1538814600000),
    //            y: 6622
    //        }, {
    //            x: new Date(1538884800000),
    //            y: 6625
    //        }
    //    ]
    //},
    //{
    //    name: 'line3',
    //    type: 'line',
    //    data: [
    //        {
    //            x: new Date(1538778600000),
    //            y: 6610
    //        }, {
    //            x: new Date(1538782200000),
    //            y: 6611
    //        }, {
    //            x: new Date(1538814600000),
    //            y: 6612
    //        }, {
    //            x: new Date(1538884800000),
    //            y: 6626
    //        }
    //    ]
    //}];

    const options :ApexOptions = {
        chart: {
        height: 350,
            type: 'line',
        },
        title: {
            text: 'CandleStick Chart',
            align: 'left'
        },
        stroke: {
            width: [3, 1]
        },
        tooltip: {
            shared: true,
            custom: [function({ seriesIndex, dataPointIndex, w }) {
            return w.globals.series[seriesIndex][dataPointIndex]
        },
                function ({ seriesIndex, dataPointIndex, w }) {
        var o = w.globals.seriesCandleO[seriesIndex][dataPointIndex]
        var h = w.globals.seriesCandleH[seriesIndex][dataPointIndex]
        var l = w.globals.seriesCandleL[seriesIndex][dataPointIndex]
        var c = w.globals.seriesCandleC[seriesIndex][dataPointIndex]
        return (
            `${o}
            ${h}
            ${l}
            ${c}
            `
        )
        }]},
        xaxis: {
            type: 'datetime'
        }
    };

    console.log("data = " + JSON.stringify(data));
        
    return (
        <div>
            <div>
                <SingleSelect value={exchange} placeholder="Select an exchange" options={exchangeOptions} onChange={exchangeChange} />
                <SingleSelect value={symbol} placeholder="Select a symbol" options={symbolOptions} onChange={symbolChange} />
                <SingleSelect value={candlestickLength} placeholder="Select an interval" options={candlestickLengths} onChange={candlestickLengthChange} />
            </div>
            <div id = "chart" >
                {candlestickChart.candlesticks.length>0 && <ReactApexChart
                    series={series}
                    options={options}
                    type="candlestick"
                    height={350}
                />}
            </div >
        </div>
    );
}

export default CandlestickChart;

