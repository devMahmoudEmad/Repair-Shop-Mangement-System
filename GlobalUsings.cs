// Global using directives for Abu Eisha Repair Shop
// This file ensures all fundamental .NET types are available throughout the project

global using System;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using System.Linq;
global using System.ComponentModel;
global using System.Runtime.CompilerServices;
global using System.Text;
global using System.IO;
global using System.Globalization;

// Data-related types
global using Microsoft.Data.Sqlite;
global using Dapper;

// Dependency injection types
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Caching.Memory;

// Avalonia types
global using Avalonia.Data.Converters;
global using Avalonia.Controls;
global using Avalonia.Data;
global using Avalonia.Threading;

// Project-specific core namespaces
global using AbuEishaRepairShop.Desktop.Models;
global using AbuEishaRepairShop.Desktop.Services;
global using AbuEishaRepairShop.Desktop.ViewModels;