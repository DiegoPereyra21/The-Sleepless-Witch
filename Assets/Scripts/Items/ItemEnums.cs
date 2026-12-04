public enum ItemState
{
    Raw,
    Processed
}

// Mesa donde vive el ítem. Si es procesable: Mortar = molible, CuttingBoard = cortable.
public enum TableType
{
    Mortar,
    CuttingBoard
}
// Diseño de la hoja del ingrediente en el grimorio.
// A: imagen principal, cortada y nota de Ofelia. B: imagen general, sin cortada ni nota. C: como A, ordenado distinto.
public enum GrimoireTemplate
{
    A,
    B,
    C
}
