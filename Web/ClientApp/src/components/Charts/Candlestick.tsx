import ArrayUtils from '../../utils/Array';
import CandlestickChartModel from '../../models/CandlestickChart';
import Checkbox from '@mui/material/Checkbox';
import ExchangeService from '../../services/Exchange';
import Grid from '@mui/material/Grid';
import IconButton from '@mui/material/IconButton';
import moment from 'moment';
import React, { useState, useRef, useEffect } from 'react';
import ReactApexChart from "react-apexcharts";
import 'react-loading-skeleton/dist/skeleton.css';
import RefreshIcon from '@mui/icons-material/Refresh';
import Skeleton from 'react-loading-skeleton';
import Symbol from '../../models/Symbol';
import { ApexOptions } from 'apexcharts';
import { CanvasJSChart } from 'canvasjs-react-charts';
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
    const rerender = (symbol: string) => {
        let foundPrecision = symbols.find(eachSymbol => eachSymbol.name === symbol)?.precision;
        foundPrecision = foundPrecision ? foundPrecision : 0;
        setPrecision(foundPrecision);
        fetchCandlestickData(exchange, symbol, foundPrecision, candlestickLength);
    }
    const symbolChange = (value: string) => {
        setSymbol(value);
        rerender(value);
    }
    const candlestickLengthChange = (value: string) => {
        setCandlestickLength(value);
        rerender(symbol);
    }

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

    function formatXDate(aValue) {
        return new Date(`${moment.utc(aValue).local().format("YYYY-MM-DDTHH:mm:ss.000")}Z`);
    }

    function getChartMinYAxisValue() {
        return Math.min(candlestickChart.low, candlestickChart.supportLine);
    }

    function getChartMaxYAxisValue() {
        return Math.max(candlestickChart.high, candlestickChart.resistanceLine);
    }

    const candlestickData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: [eachCandlestick.open, eachCandlestick.high, eachCandlestick.low, eachCandlestick.close]
        }
    });

    const supportLine = candlestickChart.supportLine;
    const supportLineData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: supportLine
        }
    });

    const resistancetLine = candlestickChart.resistanceLine;
    const resistanceLineData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: resistancetLine
        }
    });

    const ma7Data = candlestickChart.candlesticks.filter(eachCandlestick=>eachCandlestick['mA7']>0).map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: eachCandlestick['mA7']
        }
    });

    const ma25Data = candlestickChart.candlesticks.filter(eachCandlestick => eachCandlestick['mA25'] > 0).map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: eachCandlestick['mA25']
        }
    });

    const volumeData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: eachCandlestick.volume
        }
    });

    const rsiData = candlestickChart.candlesticks.map(eachCandlestick => {
        return {
            x: formatXDate(eachCandlestick.dateTimeOpen),
            y: eachCandlestick.rsi
        }
    });

    const candlestickOptions = {
        animationEnabled: true,
        theme: "dark1", // "light1", "light2", "dark1", "dark2"
        exportEnabled: true,
        subtitles: [{
            text: "All Prices are in USD"
        }],
        axisX: {
            intervalType: "minute",
            valueFormatString: "HH:mm",
        },
        axisY: {
            prefix: "$",
            minimum: getChartMinYAxisValue(),
            maximum: getChartMaxYAxisValue(),
        },
        toolTip: {
            shared: true
        },
        legend: {
            cursor: "pointer",
        },
        data: [{
            type: "candlestick",
            showInLegend: false,
            risingColor: "green",
            fallingColor: "red",
            yValueFormatString: "$#,##0.000000000",
            dataPoints: candlestickData,
        },
        {
            type: "line",
            showInLegend: false,
            name: "SupportLine",
            dataPoints: supportLineData,
        },
        {
            type: "line",
            showInLegend: false,
            name: "ResistanceLine",
            dataPoints: resistanceLineData,
        }],
    }


    let dataSeries;
    for (var i = 0; i < candlestickOptions.data.length; i++) {
        dataSeries = candlestickOptions.data[i];
        for (var j = 0; j < dataSeries.dataPoints.length; j++) {
            dataSeries.dataPoints[j].color = (dataSeries.dataPoints[j].y[0] <= dataSeries.dataPoints[j].y[3]) ? (dataSeries.risingColor ? dataSeries.risingColor : dataSeries.color) : (dataSeries.fallingColor ? dataSeries.fallingColor : dataSeries.color);
        }
    }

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
    }]
        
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
                            <Grid container>
                                <h1>Binance Data</h1>
                                <Grid xs={12}>
                                    <CanvasJSChart options={candlestickOptions} />
                                </Grid>
                            </Grid>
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
                                {/*<Checkbox value={"MA(7)"} checked={true}/>*/}
                        </div>
                    }
                </div >}
            </div>
        </div>
    );
}

export default Candlestick;

