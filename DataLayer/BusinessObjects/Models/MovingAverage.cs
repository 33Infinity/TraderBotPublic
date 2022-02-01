namespace BusinessObjects.Models {
    public class MovingAverage {
        public int Periods { get; set; }
        public double Value { get; set; }
        public string MovingAverageType { get; set; }
        public static MovingAverage New(int anAmountOfPeriods, double aValue, string aMovingAverageType) => new MovingAverage(anAmountOfPeriods, aValue, aMovingAverageType);
        private MovingAverage(int anAmountOfPeriods, double aValue, string aMovingAverageType) {
            Periods = anAmountOfPeriods;
            Value = aValue;
            MovingAverageType = aMovingAverageType;
        }
    }
}
