export default class Symbol {
    exchange: string;
    name: string;
    precision: number;

    private constructor(anExchange: string, aName: string, aPrecision: number) {
        this.exchange = anExchange;
        this.name = aName;
        this.precision = aPrecision;
    }

    static new(anExchange: string, aName: string, aPrecision: number): Symbol {
        return new Symbol(anExchange, aName, aPrecision);
    }
}