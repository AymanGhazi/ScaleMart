using System.ComponentModel.DataAnnotations;
using Shopping.Web.Models;

namespace Shopping.Web.Models.Basket
{
    public class BasketCheckoutModel
    {
        [Required(ErrorMessage = "Username is required.")]
        [StringLength(OrderingValidation.OrderNameMaxLength)]
        public string UserName { get; set; } = "";

        public Guid CustomerId { get; set; }

        public decimal TotalPrice { get; set; }

        [Required(ErrorMessage = "First name is required.")]
        [StringLength(OrderingValidation.AddressFirstLastNameMaxLength)]
        public string FirstName { get; set; } = "";

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(OrderingValidation.AddressFirstLastNameMaxLength)]
        public string LastName { get; set; } = "";

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email.")]
        [StringLength(OrderingValidation.AddressEmailMaxLength)]
        public string EmailAddress { get; set; } = "";

        [Required(ErrorMessage = "Address is required.")]
        [StringLength(OrderingValidation.AddressLineMaxLength)]
        public string AddressLine { get; set; } = "";

        [Required(ErrorMessage = "Country is required.")]
        [StringLength(OrderingValidation.AddressStateCountryMaxLength)]
        public string Country { get; set; } = "";

        [Required(ErrorMessage = "State is required.")]
        [StringLength(OrderingValidation.AddressStateCountryMaxLength)]
        public string State { get; set; } = "";

        [Required(ErrorMessage = "Zip code is required.")]
        [StringLength(OrderingValidation.AddressZipCodeMaxLength, MinimumLength = 1,
            ErrorMessage = "Zip code may not exceed 5 characters.")]
        public string ZipCode { get; set; } = "";

        [Required(ErrorMessage = "Name on card is required.")]
        [StringLength(OrderingValidation.PaymentCardNameMaxLength)]
        public string CardName { get; set; } = "";

        [Required(ErrorMessage = "Card number is required.")]
        [StringLength(OrderingValidation.PaymentCardNumberMaxLength, MinimumLength = 12,
            ErrorMessage = "Card number must be between 12 and 24 characters.")]
        public string CardNumber { get; set; } = "";

        [Required(ErrorMessage = "Expiration is required.")]
        [StringLength(OrderingValidation.PaymentExpirationMaxLength)]
        [RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$",
            ErrorMessage = "Use MM/YY with month 01–12 (e.g. 12/30).")]
        public string Expiration { get; set; } = "";

        [Required(ErrorMessage = "CVV is required.")]
        [StringLength(OrderingValidation.PaymentCvvMaxLength, MinimumLength = OrderingValidation.PaymentCvvMaxLength,
            ErrorMessage = "CVV must be exactly 3 digits.")]
        [RegularExpression(@"^\d{3}$", ErrorMessage = "CVV must be 3 digits.")]
        public string CVV { get; set; } = "";

        [Range(1, 3, ErrorMessage = "Select a payment method.")]
        public int PaymentMethod { get; set; } = 1;
    }

    public record CheckoutBasketRequest(BasketCheckoutModel BasketCheckoutDto);

    public record CheckoutBasketResponse(bool IsSuccess);
}
