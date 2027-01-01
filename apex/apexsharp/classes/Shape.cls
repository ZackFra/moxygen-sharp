public virtual class Shape {
    public String name;

    public Shape(String name) {
        this.name = name;
    }

    public virtual Decimal area() {
        return 0;
    }

    public virtual String describe() {
        return name + ':' + String.valueOf(area());
    }
}
