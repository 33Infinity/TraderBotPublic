import ArrayUtils from '../../utils/Array';
import CandlestickModel from '../../models/Candlestick';
import CandlestickChartModel from '../../models/CandlestickChart';
import Checkbox from '@mui/material/Checkbox';
import ExchangeService from '../../services/Exchange';
import Grid from '@mui/material/Grid';
import FormGroup from '@mui/material/FormGroup';
import FormControl from '@mui/material/FormControl';
import FormControlLabel from '@mui/material/FormControlLabel';
import FormLabel from '@mui/material/FormLabel';
import IconButton from '@mui/material/IconButton';
import moment from 'moment';
import Radio from '@mui/material/Radio';
import RadioGroup from '@mui/material/RadioGroup';
import React, { useState, useRef, useEffect } from 'react';
import ReactApexChart from "react-apexcharts";
import 'react-loading-skeleton/dist/skeleton.css';
import RefreshIcon from '@mui/icons-material/Refresh';
import Skeleton from 'react-loading-skeleton';
import Symbol from '../../models/Symbol';
import { ApexOptions } from 'apexcharts';
import { CanvasJSChart } from 'canvasjs-react-charts';
import { brown, lightBlue, purple, yellow, pink, red, orange } from '@mui/material/colors';
import { SingleSelect } from 'react-select-material-ui';

const candlestickLengths: string[] = ['1m', '3m', '5m', '15m', '1h'];

function mapCandlestickLength(aLength: string):number {
    switch (aLength) {
        case '1m':
            return 1;
        case '3m':
            return 3;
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
        case '3m':
            return 480;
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

enum colors {
    YELLOW = "#ffeb3b",
    BROWN = "#5d4037",
    LIGHTBLUE = "#4fc3f7",
    PURPLE = "#5e35b1",
    PINK = "#dd33fa",
    ORANGE = "#ff9100",
    RED = "#b2102f",
}

enum movingAverageTypes {
    SIMPLE = "Simple",
    EXPONENTIAL = "Exponential"
}

enum candlestickTypes {
    TRADITIONAL = "Traditional",
    HEIKENASHI = "Heiken Ashi"
}

const Candlestick: React.FC<Props> = (props: Props) => {
    const [loading, setLoading] = useState(false);
    const [candlestickLength, setCandlestickLength] = useState('5m');
    const [symbol, setSymbol] = useState('');
    const [exchange, setExchange] = useState('');
    const [precision, setPrecision] = useState(0);
    const [candlestickChart, setCandlestickChart] = useState<CandlestickChartModel>(CandlestickChartModel.empty);
    const [movingAverageType, setMovingAverageType] = useState<string>(movingAverageTypes.SIMPLE);
    const [candlestickType, setCandlestickType] = useState<string>(candlestickTypes.TRADITIONAL);

    const [ma3Checked, setMa3Checked] = useState(false);
    const [ma6Checked, setMa6Checked] = useState(false);
    const [ma7Checked, setMa7Checked] = useState(false);
    const [ma9Checked, setMa9Checked] = useState(false);
    const [ma21Checked, setMa21Checked] = useState(false);
    const [ma77Checked, setMa77Checked] = useState(false);
    const [ma230Checked, setMa230Checked] = useState(false);

    const { symbols } = props;
    const symbolOptions = symbols.filter(eachSymbol => eachSymbol.exchange === exchange).map(eachSymbol => eachSymbol.name).sort();
    const exchangeOptions = symbols.map(eachSymbol => eachSymbol.exchange).filter(ArrayUtils.onlyUnique);

    const exchangeChange = (value: string) => setExchange(value);
    const rerender = (symbol: string, length: string) => {
        let foundPrecision = symbols.find(eachSymbol => eachSymbol.name === symbol)?.precision;
        foundPrecision = foundPrecision ? foundPrecision : 0;
        setPrecision(foundPrecision);
        fetchCandlestickData(exchange, symbol, foundPrecision, length, candlestickType);
    }
    const symbolChange = (value: string) => {
        setSymbol(value);
        rerender(value, candlestickLength);
    }
    const candlestickLengthChange = (value: string) => {
        setCandlestickLength(value);
        rerender(symbol, value);
    }

    async function fetchCandlestickData(anExchange: string, aSymbol: string, aPrecision: number, aCandlestickLength: string, candlestickType: string) {
        let candlestickChart: CandlestickChartModel = CandlestickChartModel.empty();
        if (anExchange === '' || aSymbol === '') {
            setCandlestickChart(CandlestickChartModel.empty());
            return;
        }
        setLoading(true);
        candlestickChart = await ExchangeService.getCandlestickChartByExchangeSymbol(anExchange, aSymbol, aPrecision, mapCandlestickLength(aCandlestickLength),
            mapCandlestickDuration(aCandlestickLength), candlestickType === candlestickTypes.TRADITIONAL);
        setCandlestickChart(candlestickChart);
        setLoading(false);
    }

    async function refresh() {
        fetchCandlestickData(exchange, symbol, precision, candlestickLength, candlestickType);
    }

    function handleCandlestickTypeChange(aValue) {
        setCandlestickType(aValue);
        fetchCandlestickData(exchange, symbol, precision, candlestickLength, aValue);
    }

    function formatXDate(aValue) {
        return moment.utc(aValue).local().toDate();
    }

    function getChartMinYAxisValue() {
        return Math.min(candlestickChart.low, candlestickChart.supportLine);
    }

    function getChartMaxYAxisValue() {
        return Math.max(candlestickChart.high, candlestickChart.resistanceLine);
    }
    
    function getMovingAverageData(someCandlesticks: CandlestickModel[], anAmountOfPeriods: number) {
        return someCandlesticks.map(eachCandlestick => {
            return {
                x: formatXDate(eachCandlestick.dateTimeOpen),
                y: eachCandlestick.movingAverages.find(eachAverage => eachAverage.periods == anAmountOfPeriods && eachAverage.movingAverageType === movingAverageType)?.value
            }
        });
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

    const ma3Data = getMovingAverageData(candlestickChart.candlesticks, 3);
    const ma6Data = getMovingAverageData(candlestickChart.candlesticks, 6);
    const ma7Data = getMovingAverageData(candlestickChart.candlesticks, 7);
    const ma9Data = getMovingAverageData(candlestickChart.candlesticks, 9);
    const ma21Data = getMovingAverageData(candlestickChart.candlesticks, 21);
    const ma77Data = getMovingAverageData(candlestickChart.candlesticks, 77);
    const ma230Data = getMovingAverageData(candlestickChart.candlesticks, 230);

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

    const data: any = [{
        type: "candlestick",
        showInLegend: false,
        risingColor: "green",
        fallingColor: "red",
        yValueFormatString: "$#,##0.000000000",
        dataPoints: candlestickData,
    },
    {
        type: "line",
        color: "pink",
        showInLegend: false,
        name: "SupportLine",
        dataPoints: supportLineData,
    },
    {
        type: "line",
        showInLegend: false,
        name: "ResistanceLine",
        dataPoints: resistanceLineData,
    }];

    if (ma3Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.PINK,
            name: "MA(3)",
            dataPoints: ma3Data,
            markerType: "none",
        });
    }

    if (ma6Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.ORANGE,
            name: "MA(6)",
            dataPoints: ma6Data,
            markerType: "none",
        });
    }

    if (ma7Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.YELLOW,
            name: "MA(7)",
            dataPoints: ma7Data
        });
    }

    if (ma9Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.RED,
            name: "MA(9)",
            dataPoints: ma9Data,
            markerType: "none",
        });
    }

    if (ma21Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.LIGHTBLUE,
            name: "MA(21)",
            dataPoints: ma21Data,
        });
    }

    if (ma77Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.BROWN,
            name: "MA(77)",
            dataPoints: ma77Data,
        });
    }

    if (ma230Checked) {
        data.push({
            type: "line",
            showInLegend: false,
            color: colors.PURPLE,
            name: "MA(230)",
            dataPoints: ma230Data,
        });
    }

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
            includeZero: false,
        },
        axisY: {
            prefix: "$",
            minimum: getChartMinYAxisValue(),
            maximum: getChartMaxYAxisValue(),
            includeZero: false,
        },
        toolTip: {
            shared: true,
            contentFormatter: function (e) {
                const date = moment(e.entries[0].dataPoint.x).format("HH:mm");
                const div = `<div>
                                <div>open: ${e.entries[0].dataPoint.y[0]}</div>
                                <div>high: ${e.entries[0].dataPoint.y[1]}</div>
                                <div>low: ${e.entries[0].dataPoint.y[2]}</div>
                                <div>close: ${e.entries[0].dataPoint.y[3]}</div>
                                <div>${date}</div>
                            </div>`;
                return div;
            }
        },
        legend: {
            cursor: "pointer",
        },
        data: data
    }

    let dataSeries;
    for (var i = 0; i < candlestickOptions.data.length; i++) {
        dataSeries = candlestickOptions.data[i];
        for (var j = 0; j < dataSeries.dataPoints.length; j++) {
            dataSeries.dataPoints[j].color = (dataSeries.dataPoints[j].y[0] <= dataSeries.dataPoints[j].y[3]) ? (dataSeries.risingColor ? dataSeries.risingColor : dataSeries.color) : (dataSeries.fallingColor ? dataSeries.fallingColor : dataSeries.color);
            if (dataSeries.dataPoints[j].y == 0) {
                dataSeries.dataPoints[j].visible = false;
            }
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
                            <Grid container>
                                <Grid xs={2}>
                                    <FormControl>
                                        <FormLabel>Moving Average Type</FormLabel>
                                        <RadioGroup defaultValue={movingAverageType} onChange={(event) => setMovingAverageType(event.target.value)}>
                                            <FormControlLabel value={movingAverageTypes.SIMPLE} control={<Radio />} label={movingAverageTypes.SIMPLE} />
                                            <FormControlLabel value={movingAverageTypes.EXPONENTIAL} control={<Radio />} label={movingAverageTypes.EXPONENTIAL} />
                                        </RadioGroup>
                                    </FormControl>
                                </Grid>
                                <Grid xs={2}>
                                    <FormControl>
                                        <FormLabel>Candlestick Type</FormLabel>
                                    <RadioGroup defaultValue={candlestickType} onChange={(event) => handleCandlestickTypeChange(event.target.value)}>
                                            <FormControlLabel value={candlestickTypes.TRADITIONAL} control={<Radio />} label={candlestickTypes.TRADITIONAL} />
                                            <FormControlLabel value={candlestickTypes.HEIKENASHI} control={<Radio />} label={candlestickTypes.HEIKENASHI} />
                                        </RadioGroup>
                                    </FormControl>
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma3Checked} onChange={() => setMa3Checked(!ma3Checked)} sx={{ color: pink[500], '&.Mui-checked': { color: pink[500] } }} />} label="MA(3)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma6Checked} onChange={() => setMa6Checked(!ma6Checked)} sx={{ color: orange[500], '&.Mui-checked': { color: orange[500] } }} />} label="MA(6)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma7Checked} onChange={() => setMa7Checked(!ma7Checked)} sx={{ color: yellow[300], '&.Mui-checked': { color: yellow[300] } }} />} label="MA(7)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma9Checked} onChange={() => setMa9Checked(!ma9Checked)} sx={{ color: red[500], '&.Mui-checked': { color: red[500] } }} />} label="MA(9)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma21Checked} onChange={() => setMa21Checked(!ma21Checked)} sx={{ color: lightBlue[500], '&.Mui-checked': { color: lightBlue[500] } }} />} label="MA(21)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma77Checked} onChange={() => setMa77Checked(!ma77Checked)} sx={{ color: brown[700], '&.Mui-checked': { color: brown[700] } }} />} label="MA(77)" />
                                </Grid>
                                <Grid xs={1}>
                                    <FormControlLabel control={<Checkbox checked={ma230Checked} onChange={() => setMa230Checked(!ma230Checked)} sx={{ color: purple[600], '&.Mui-checked': { color: purple[600] } }} />} label="MA(230)" />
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
                        </div>
                    }
                </div >}
            </div>
        </div>
    );
}

export default Candlestick;

