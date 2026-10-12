using AutoMapper;
using InventoryManagement.Models;
using InventoryManagement.ViewModels;

namespace InventoryManagement.Mappings
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            CreateMap<TransactionCreateViewModel, InventoryTransaction>()
                .ForMember(dest => dest.TransactionId, opt => opt.Ignore())           
                .ForMember(dest => dest.ClosingStock, opt => opt.Ignore())    
                .ForMember(dest => dest.Product, opt => opt.Ignore())                
                .ForMember(dest => dest.RecordedAt, opt => opt.Ignore())           
                .ForMember(dest => dest.LastModifiedAt, opt => opt.Ignore());          

            CreateMap<InventoryTransaction, TransactionCreateViewModel>()
                .ForMember(dest => dest.Products, opt => opt.Ignore());

            CreateMap<ForecastCalculation, ForecastViewModel>()
                .ForMember(dest => dest.ProductName, opt => opt.Ignore())
                .ForMember(dest => dest.Category, opt => opt.Ignore())
                .ForMember(dest => dest.Supplier, opt => opt.Ignore())
                .ForMember(dest => dest.LeadTimeDays, opt => opt.Ignore())
                .ForMember(dest => dest.UnitCost, opt => opt.Ignore())
                .ForMember(dest => dest.CurrentStock, opt => opt.Ignore())
                .ForMember(dest => dest.IsAlertActive, opt => opt.Ignore())
                .ForMember(dest => dest.StockStatusBadge, opt => opt.Ignore());

            CreateMap<ForecastViewModel, ForecastDetailViewModel>()
                .ForMember(dest => dest.SSAForecast, opt => opt.Ignore())
                .ForMember(dest => dest.SSAError, opt => opt.Ignore())
                .ForMember(dest => dest.SSAModelExists, opt => opt.Ignore());
        }
    }
}