import React, { useState, useEffect } from 'react';
import CandlestickChart from './Charts/Candlestick';
import ExchangeService from '../services/Exchange';
import Symbol from '../models/Symbol';
import { connect } from 'react-redux';

const Home: React.FC = () => {
    useEffect(() => {
        async function getSymbols() {
            const symbols = await ExchangeService.getSymbols();
            setSymbols(symbols);
        }
        getSymbols();
    }, []);
    const [symbols, setSymbols] = useState<Symbol[]>([])
    return (
        <div>
            <CandlestickChart symbols={symbols}/>
        </div>
    );
}

export default connect()(Home);
