namespace PieceOfCake.Core.Common.Resources;

public interface IUserErrors
{
    public string NameIsMandatory { get; }
    public string NameExceedsMaxLength { get; }
    public string NameBelowMinLength { get; }
    public string NameAlreadyExists { get; }
    public string SequenceContainsNoElements { get; }
    public string IdNotFound { get; }
    public string IdMismatch { get; }
    public string QuantityMustBeGraterThanZero { get; }
    public string DescriptionExceedsMaxLength { get; }
    public string DescriptionIsMandatory { get; }
    public string ServingSizeMustBeGraterThanOne { get; }
    public string ServingSizeMustBeLessThanByteLimit { get; }
    public string InvalidStateTransition { get; }
    public string IngredientAlreadyExists { get; }
    public string ItemIsInUse { get; }
    public string OnlyAdminCanSearchPrivateDishes { get; }
    public string OnlyOwnerCanChange { get; }
    public string OnlyOwnerOrEditorCanChange { get; }
    public string PeriodStartDateLaterThanEndDate { get; }
    public string MenuMustHaveAtLeastOneServing { get; }
    public string StartDateIsMandatory { get; }
    public string EndDateIsMandatory { get; }
    public string MealsWithoutDishes { get; }
    public string DishMustHaveIngredients { get; }
    public string DishMustHaveMenuOfTheDayType { get; }
    public string MealOfTheDayTypeAlreadyExists { get; }
    public string MenuMustHaveAtleastOnePerson { get; }
    public string MenuExceedsMaxDays { get; }
    public string MenuExceedsMaxPeople { get; }
    public string MenuHasMorePeople { get; }
    public string MenuHasNoFreePlace { get; }
    public string MenuPeopleMustBeUnique { get; }
    public string MenuPersonNeedsUserOrName { get; }
    public string CodeIsWrong { get; }
    public string DisplayNameHasAtSign { get; }
    public string EmailAlreadyExists { get; }
    public string EmailIsInvalid { get; }
    public string EmailNotConfirmed { get; }
    public string EmailNotFound { get; }
    public string LanguageNotFound { get; }
    public string LoginFailed { get; }
    public string LoginLockedOut { get; }
    public string OwnAdminAccount { get; }
    public string OwnAdminRole { get; }
    public string OwnManageAdmin { get; }
    public string PasswordIsWrong { get; }
    public string PasswordRequiresDigit { get; }
    public string PasswordRequiresLower { get; }
    public string PasswordRequiresSymbol { get; }
    public string PasswordRequiresUpper { get; }
    public string PasswordTooShort { get; }
    public string TooManyTries { get; }
    public string UsersNotFound { get; }
}
