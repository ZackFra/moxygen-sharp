public class Circle extends Shape {
    public Decimal radius;

    public Circle(Decimal radius) {
        super('circle');
        this.radius = radius;
    }

    public override Decimal area() {
        return radius * radius * 3;
    }
}
