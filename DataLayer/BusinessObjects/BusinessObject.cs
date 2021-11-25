namespace BusinessObjects {
    public abstract class BusinessObject<T> {
        public abstract void Save();
        public abstract T Get();
        public abstract void Delete();
        public abstract void Update();
    }
}