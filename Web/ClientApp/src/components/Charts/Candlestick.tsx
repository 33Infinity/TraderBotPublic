import AddIcon from '@mui/icons-material/Add';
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
import MovingAverageModal from './MovingAverageModal';
import Radio from '@mui/material/Radio';
import RadioGroup from '@mui/material/RadioGroup';
import React, { useState } from 'react';
import ReactApexChart from "react-apexcharts";
import 'react-loading-skeleton/dist/skeleton.css';
import RefreshIcon from '@mui/icons-material/Refresh';
import Skeleton from 'react-loading-skeleton';
import Symbol from '../../models/Symbol';
import Typography from "@material-ui/core/Typography";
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

function getMappedColor(aColor: string): string {
    let ret = "";
    Object.entries(colors).forEach((key) => {
        if (key[0] === aColor) {
            ret = key[1];
        }
    });
    return ret;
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

type MovingAverageUIElement = {
    color: string;
    periods: number;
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
    const [addMovingAverageModalOpen, setAddMovingAverageModalOpen] = useState<boolean>(false);
    const [movingAverageUIElements, setMovingAverageUIElements] = useState<MovingAverageUIElement[]>([]);

    const { symbols } = props;
    const symbolOptions = symbols.filter(eachSymbol => eachSymbol.exchange === exchange).map(eachSymbol => eachSymbol.name).sort();
    const exchangeOptions = symbols.map(eachSymbol => eachSymbol.exchange).filter(ArrayUtils.onlyUnique);
    const movingAveragePeriodOptions = Array.from(Array(200), (x, index) => (index + 1).toString());
    const movingAverageColorOptions: string[] = [];
    Object.keys(colors).forEach((key) => {
        movingAverageColorOptions.push(key);
    });

    function addMovingAverage(aPeriod, aColor) {
        const newElement: MovingAverageUIElement = {
            periods: aPeriod,
            color: aColor,
        }
        const currentMovingAverageUIElements = movingAverageUIElements;
        currentMovingAverageUIElements.push(newElement);
        setMovingAverageUIElements(currentMovingAverageUIElements);
    }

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

    movingAverageUIElements.forEach(eachElement => {
        data.push({
            type: "line",
            showInLegend: false,
            color: getMappedColor(eachElement.color),
            name: `MA(${eachElement.periods})`,
            dataPoints: getMovingAverageData(candlestickChart.candlesticks, eachElement.periods),
            markerType: "none",
        });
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
                            <MovingAverageModal modalOpen={addMovingAverageModalOpen} closeModal={() => setAddMovingAverageModalOpen(false)} movingAveragePeriodOptions={movingAveragePeriodOptions}
                                movingAverageColorOptions={movingAverageColorOptions} add={addMovingAverage}/>
                            <Grid xs={1}>
                                <IconButton onClick={() => setAddMovingAverageModalOpen(true)}>
                                    <Typography variant="subtitle1">
                                        Add Moving Average
                                    </Typography>
                                    <AddIcon />
                                </IconButton>
                            </Grid>
                            {movingAverageUIElements.map(eachElement => {
                                return <FormControlLabel control={<Checkbox checked={true} sx={{ color: eachElement.color, '&.Mui-checked': { color: getMappedColor(eachElement.color) } }} />} label={`MA(${eachElement.periods})`} />
                            })}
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

