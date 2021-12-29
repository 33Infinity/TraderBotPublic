import * as React from 'react';
import CandlestickChart from './Charts/Candlestick';
import { connect } from 'react-redux';

const Home: React.FC = () => {
    async function clicked() {
        //const response = await fetch('api/candlestickchart/getcandlestickchart/?id=1');
        //fetch('api/candlestickchart/getcandlestickchart/?id=1').then((response) => {
        //    alert(response.content);
        //});
        //alert(response);
        fetch('api/candlestickchart/getcandlestickchart/?id=1')
            .then(function (response) {
                return response.json();
            })
            .then(function (myJson) {
                alert(JSON.stringify(myJson));
            });
    }
    return (
        <div>
            <CandlestickChart/>
            <button onClick={clicked}>click</button>
        </div>
    );
}

export default connect()(Home);
