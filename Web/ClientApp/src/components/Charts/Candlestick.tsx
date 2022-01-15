import ArrayUtils from '../../utils/Array';
import CandlestickChartModel from '../../models/CandlestickChart';
import ExchangeService from '../../services/Exchange';
import Grid from '@mui/material/Grid';
import IconButton from '@mui/material/IconButton';
import moment from 'moment';
import React, { useState } from 'react';
import ReactApexChart from "react-apexcharts";
import 'react-loading-skeleton/dist/skeleton.css';
import RefreshIcon from '@mui/icons-material/Refresh';
import Skeleton from 'react-loading-skeleton';
import Symbol from '../../models/Symbol';
import { ApexOptions } from 'apexcharts';
import { SingleSelect } from 'react-select-material-ui';

const candlestickLengths: string[] = ['1m', '5m', '15m', '1h'];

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
            return 1440;
    }
}

interface Props {
    symbols: Symbol[],
}

const Candlestick: React.FC<Props> = (props: Props) => {
    const [loading, setLoading] = useState(false);
    const [candlestickLength, setCandlestickLength] = useState('5m');
    const [symbol, setSymbol] = useState('');
    const [exchange, setExchange] = useState('');
    const [precision, setPrecision] = useState(0);
    const [candlestickChart, setCandlestickChart] = useState<CandlestickChartModel>(CandlestickChartModel.empty);


    const { symbols } = props;
    const symbolOptions = symbols.filter(eachSymbol => eachSymbol.exchange === exchange).map(eachSymbol => eachSymbol.name).sort();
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
        setLoading(true);
        candlestickChart = await ExchangeService.getCandlestickChartByExchangeSymbol(anExchange, aSymbol, aPrecision, mapCandlestickLength(aCandlestickLength), mapCandlestickDuration(aCandlestickLength));
        setCandlestickChart(candlestickChart);
        setLoading(false);
    }

    async function refresh() {
        fetchCandlestickData(exchange, symbol, precision, candlestickLength);
    }

    const data = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: [eachCandlestick.open, eachCandlestick.high, eachCandlestick.low, eachCandlestick.close]
        }
    });

    const supportLine = candlestickChart.supportLine;
    const supportLineData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: supportLine
        }
    });

    const resistancetLine = candlestickChart.resistanceLine;
    const resistanceLineData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: resistancetLine
        }
    });

    const ma7Data = candlestickChart.candlesticks.filter(eachCandlestick=>eachCandlestick['mA7']>0).map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: eachCandlestick['mA7']
        }
    });

    const ma25Data = candlestickChart.candlesticks.filter(eachCandlestick => eachCandlestick['mA25'] > 0).map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: eachCandlestick['mA25']
        }
    });

    const volumeData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: eachCandlestick.volume
        }
    });

    const rsiData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: moment.utc(eachCandlestick.dateTimeOpen).local(),
            y: eachCandlestick.rsi
        }
    });

    const candlestickSeries = [{
            type: 'candlestick',
            data: data,
        },
        {
            name: 'Support Line',
            type: 'line',
            data: supportLineData,
        },
        {
            name: 'Resistance Line',
            type: 'line',
            data: resistanceLineData,
        },
        {
            name: 'MA(7)',
            type: 'line',
            data: ma7Data,
            stroke: {
                show: true,
                curve: 'smooth',
                lineCap: 'butt',
                colors: ['#F46036', '#F46036', '#F46036'],
                width: 2,
                dashArray: 0,
            }
        },
        {
            name: 'MA(25)',
            type: 'line',
            data: ma25Data,
        },
    ];

    const volumeSeries = [{
            name: 'Volume',
            type: 'bar',
            data: volumeData,
        }
    ];

    const rsiSeries = [{
            name: 'RSI',
            type: 'line',
            data: rsiData,
        }
    ]

    const candlestickOptions: ApexOptions = {
        chart: {
            height: 350,
            type: 'line',
        },
        title: {
            text: '',
            align: 'left'
        },
        stroke: {
            width: [2, 1]
        },
        xaxis: {
            type: 'datetime',
            labels: {
                datetimeUTC: false,
            }
        },
        legend: {
            show: false,
        },
        tooltip: {
            shared: false,
            custom: [function ({ seriesIndex, dataPointIndex, w }) {
                var o = w.globals.seriesCandleO[seriesIndex][dataPointIndex]
                var h = w.globals.seriesCandleH[seriesIndex][dataPointIndex]
                var l = w.globals.seriesCandleL[seriesIndex][dataPointIndex]
                var c = w.globals.seriesCandleC[seriesIndex][dataPointIndex]
                var d = moment(w.globals.seriesX[seriesIndex][dataPointIndex]).format('HH:mm')
                return (
                    `<div>Open: ${o}</div>
                    <div>High: ${h}</div>
                    <div>Low: ${l}</div>
                    <div>Close: ${c}</div>
                    <div>Time: ${d}</div>
                    `
                )
            }]
        },
    };

    const volumeOptions: ApexOptions = {
        chart: {
            height: 350,
            type: 'bar',
        },
        title: {
            text: 'Volume',
            align: 'left'
        },
        xaxis: {
            type: 'datetime',
            labels: {
                datetimeUTC: false,
            }
        },
        legend: {
            show: false,
        },
        dataLabels: {
            enabled: false,
        }
    }

    const rsiOptions: ApexOptions = {
        chart: {
            height: 350,
            type: 'line',
        },
        title: {
            text: 'RSI',
            align: 'left'
        },
        xaxis: {
            type: 'datetime',
            labels: {
                datetimeUTC: false,
            }
        },
        legend: {
            show: false,
        },
        dataLabels: {
            enabled: false,
        }
    }
        
    return (
        <div>
            <div>
                <div>
                    <Grid container>
                        <Grid xs={8}>
                            <SingleSelect value={exchange} placeholder="Select an exchange" options={exchangeOptions} onChange={exchangeChange} />
                        </Grid>
                        <Grid xs={2}>
                            <SingleSelect value={symbol} placeholder="Select a symbol" options={symbolOptions} onChange={symbolChange} />
                        </Grid>
                        <Grid xs={1}>
                            <SingleSelect value={candlestickLength} placeholder="Select an interval" options={candlestickLengths} onChange={candlestickLengthChange} />
                        </Grid>
                        <Grid xs={1}>
                            <IconButton onClick={refresh}>
                                <RefreshIcon />
                            </IconButton>
                        </Grid>
                    </Grid>
                </div>
                {loading && <Skeleton count={5} />}
                {!loading &&
                <div>
                    {candlestickChart.candlesticks.length > 0 &&
                        <div>
                            <div>
                                <ReactApexChart
                                    series={candlestickSeries}
                                    options={candlestickOptions}
                                    type="candlestick"
                                    height={550}
                                />
                            </div>
                            <div>
                                <ReactApexChart
                                    series={volumeSeries}
                                    options={volumeOptions}
                                    type="bar"
                                    height={350}
                                />
                            </div>
                            <div>
                                <ReactApexChart
                                    series={rsiSeries}
                                    options={rsiOptions}
                                    type="line"
                                    height={350}
                                />
                            </div>
                        </div>
                    }
                </div >}
            </div>
        </div>
    );
}

export default Candlestick;

