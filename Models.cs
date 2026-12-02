namespace FastFoodPOS;

public class MenuItemInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Category { get; set; } = "";
}

public class AddOn
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
}

public class OrderLine
{
    public int ItemId { get; set; }
    public string Item { get; set; } = "";
    public decimal BasePrice { get; set; }
    public int Qty { get; set; } = 1;

    public List<string> Extras { get; } = new List<string>();
    public decimal ExtraPrice { get; set; }

    public decimal UnitPrice => BasePrice + ExtraPrice;
    public decimal Total => UnitPrice * Qty;
    public string ExtrasText => string.Join(", ", Extras);

    public void SetExtras(List<AddOn> chosen)
    {
        Extras.Clear();
        ExtraPrice = 0m;
        foreach (AddOn addOn in chosen)
        {
            Extras.Add(addOn.Name);
            ExtraPrice += addOn.Price;
        }
    }
}

public class Order
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Payment { get; set; } = "Cash";
    public string Status { get; set; } = "Paid";
    public List<OrderLine> Lines { get; } = new List<OrderLine>();

    public bool IsVoided => Status == "Voided";

    public decimal Subtotal
    {
        get
        {
            decimal sum = 0m;
            foreach (OrderLine line in Lines) sum += line.Total;
            return sum;
        }
    }

    public decimal Tax => Math.Round(Subtotal * App.TaxRate, 2);
    public decimal Total => Subtotal + Tax;
}

public class KitchenTicket
{
    public int OrderNo { get; set; }
    public DateTime Created { get; set; }
    public string Lines { get; set; } = "";

    public int AgeMinutes
    {
        get
        {
            int minutes = (int)(DateTime.Now - Created).TotalMinutes;
            return minutes < 0 ? 0 : minutes;
        }
    }
}
