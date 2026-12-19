MERGE INTO dbo.PortalConfiguration AS target
USING (VALUES(N'Vector', N'Vector collection and items configuration', 1, '2099-12-31 00:00:00.000', N'Portal', N'[
  {
    "CollectionName": "Cars",
    "ItemCategory": "Product"
  }
]')) AS source(Name, Description, IsEnabled, Expiry, SysCode, Settings)
ON target.Name = source.Name
WHEN MATCHED THEN
  UPDATE SET
    Description = source.Description,
    IsEnabled = source.IsEnabled,
    Expiry = source.Expiry,
    SysCode = source.SysCode,
    Settings = source.Settings
WHEN NOT MATCHED THEN
  INSERT (Name, Description, IsEnabled, Expiry, SysCode, Settings)
  VALUES (source.Name, source.Description, source.IsEnabled, source.Expiry, source.SysCode, source.Settings);