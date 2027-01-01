public class Rectangle extends Shape {
    public Decimal width;
    public Decimal height;

    public Rectangle(Decimal width, Decimal height) {
        super('rectangle');
        this.width = width;
        this.height = height;
    }

    public override Decimal area() {
        return width * height;
    }

    public override String describe() {
        return super.describe() + ':' + String.valueOf(width) + 'x' + String.valueOf(height);
    }
}
