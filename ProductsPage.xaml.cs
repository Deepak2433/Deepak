namespace MauiAppMVVMDEMO.Pages;

public partial class ProductsPage : ContentPage
{
	public ProductsPage()
	{
		InitializeComponent();
	}

    private int quantity = 0;
    private int tonedMilkQty = 0;
    private int doubleTonedMilkQty = 0;
    private int standardisedMilkQty = 0;

    private void OnAddClicked(object sender, EventArgs e)
    {
        quantity = 1;
        lblQuantity.Text = quantity.ToString();

        btnAdd.IsVisible = false;
        QuantityLayout.IsVisible = true;
    }

    private void OnPlusClicked(object sender, EventArgs e)
    {
        quantity++;
        lblQuantity.Text = quantity.ToString();
    }

    private void OnMinusClicked(object sender, EventArgs e)
    {
        quantity--;

        if (quantity <= 0)
        {
            quantity = 0;
            QuantityLayout.IsVisible = false;
            btnAdd.IsVisible = true;
        }
        else
        {
            lblQuantity.Text = quantity.ToString();
        }
    }

    private void OnTonedMilkAddClicked(object sender, EventArgs e)
    {
        tonedMilkQty = 1;
        lblTonedMilkQuantity.Text = tonedMilkQty.ToString();

        btnTonedMilkAdd.IsVisible = false;
        TonedMilkQuantityLayout.IsVisible = true;
    }

    private void OnTonedMilkPlusClicked(object sender, EventArgs e)
    {
        tonedMilkQty++;
        lblTonedMilkQuantity.Text = tonedMilkQty.ToString();
    }

    private void OnTonedMilkMinusClicked(object sender, EventArgs e)
    {
        tonedMilkQty--;     

        if (tonedMilkQty <= 0)
        {
            tonedMilkQty = 0;

            TonedMilkQuantityLayout.IsVisible = false;
            btnTonedMilkAdd.IsVisible = true;
        }
        else
        {
            lblTonedMilkQuantity.Text = tonedMilkQty.ToString();
        }
    }
    private void OnDoubleTonedMilkAddClicked(object sender, EventArgs e)
    {
        doubleTonedMilkQty = 1;
        lblDoubleTonedMilkQuantity.Text = doubleTonedMilkQty.ToString();

        btnDoubleTonedMilkAdd.IsVisible = false;
        DoubleTonedMilkQuantityLayout.IsVisible = true;
    }

    private void OnDoubleTonedMilkPlusClicked(object sender, EventArgs e)
    {
        doubleTonedMilkQty++;
        lblDoubleTonedMilkQuantity.Text = doubleTonedMilkQty.ToString();
    }

    private void OnDoubleTonedMilkMinusClicked(object sender, EventArgs e)
    {
        doubleTonedMilkQty--;

        if (doubleTonedMilkQty <= 0)
        {
            doubleTonedMilkQty = 0;
            btnDoubleTonedMilkAdd.IsVisible = true;
            DoubleTonedMilkQuantityLayout.IsVisible = false;
        }
        else
        {
            lblDoubleTonedMilkQuantity.Text = doubleTonedMilkQty.ToString();
        }
    }

    private void OnStandardisedMilkAddClicked(object sender, EventArgs e)
    {
        standardisedMilkQty = 1;
        lblStandardisedMilkQuantity.Text = standardisedMilkQty.ToString();

        btnStandardisedMilkAdd.IsVisible = false;
        StandardisedMilkQuantityLayout.IsVisible = true;
    }

    private void OnStandardisedMilkPlusClicked(object sender, EventArgs e)
    {
        standardisedMilkQty++;
        lblStandardisedMilkQuantity.Text = standardisedMilkQty.ToString();
    }

    private void OnStandardisedMilkMinusClicked(object sender, EventArgs e)
    {
        standardisedMilkQty--;

        if (standardisedMilkQty <= 0)   
        {
            standardisedMilkQty = 0;

            btnStandardisedMilkAdd.IsVisible = true;
            StandardisedMilkQuantityLayout.IsVisible = false;
        }
        else
        {
            lblStandardisedMilkQuantity.Text = standardisedMilkQty.ToString();
        }
    }

}