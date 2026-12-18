namespace Nop.Plugin.Misc.BuildMart.Services;

public class SeedFile
{
    public List<SeedCategory> Categories { get; set; } = new();
    public List<SeedProduct> Products { get; set; } = new();
}

public class SeedText
{
    public string Name { get; set; }
    public string Desc { get; set; }
    public string Short { get; set; }
    public string Full { get; set; }
    public List<string> Features { get; set; } = new();
}

public class SeedCategory
{
    public string Key { get; set; }
    public int Order { get; set; }
    public string Image { get; set; }
    public string Banner { get; set; }
    public SeedText En { get; set; }
    public SeedText Ar { get; set; }
}

public class SeedProduct
{
    public int Category { get; set; }
    public string Sku { get; set; }
    public string Image { get; set; }
    public decimal Price { get; set; }
    public decimal OldPrice { get; set; }
    public decimal Weight { get; set; }
    public int Stock { get; set; }
    public bool ShowOnHomepage { get; set; }
    public bool MarkAsNew { get; set; }
    public int Order { get; set; }
    public List<string> Tags { get; set; } = new();
    public string Keywords { get; set; }
    public SeedText En { get; set; }
    public SeedText Ar { get; set; }
}
